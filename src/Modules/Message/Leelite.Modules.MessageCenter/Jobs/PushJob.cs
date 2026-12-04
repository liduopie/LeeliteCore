using Hangfire.Console;
using Hangfire.Server;

using Leelite.Core.BackgroundJob;
using Leelite.Framework.Data.Query;
using Leelite.Framework.Data.Query.Paging;
using Leelite.Modules.MessageCenter.Dtos.PushRecordDtos;
using Leelite.Modules.MessageCenter.Models.PushRecordAgg;
using Leelite.Modules.MessageCenter.Repositories;

using System;
using System.Collections.Generic;

namespace Leelite.Modules.MessageCenter.Jobs
{
    [RecurringJob("*/1 * * * *", RecurringJobId = "消息推送任务", Queue = HangfireQueues.MessageCenter)]
    public class PushJob : IRecurringJob
    {
        private readonly IPushPlatformRepository _platformRepository;
        private readonly IPushRecordRepository _pushRecordRepository;
        private readonly IPushProviderFactory _pushProviderFactory;

        private readonly IDictionary<int, IPushProvider> _providerCache = new Dictionary<int, IPushProvider>();

        public PushJob(
            IPushPlatformRepository platformRepository,
            IPushRecordRepository pushRecordRepository,
            IPushProviderFactory providerFactory)
        {
            _platformRepository = platformRepository;
            _pushRecordRepository = pushRecordRepository;
            _pushProviderFactory = providerFactory;
        }

        /// <summary>
        /// 加载启用的推送平台到缓存。
        /// 构造期不查库：新环境首次启动时数据库尚未迁移（Hangfire 激活早于迁移服务）。
        /// </summary>
        private void LoadPlatforms()
        {
            if (_providerCache.Count > 0) return;

            var platforms = _platformRepository.Find(c => c.IsEnabled);

            foreach (var item in platforms)
            {
                _providerCache.Add(item.Id, _pushProviderFactory.Create(item));
            }
        }

        public void Execute(PerformContext context)
        {
            LoadPlatforms();

            // 获取待推送记录：Waiting 直推；Failed 且未达重试上限（RetriesNum<MaxRetryCount）
            // 一并重投——计数达 3 次后为终态，不再轮询（管理端人工重置后可再投）。
            var parameter = new PushRecordQueryParameter()
            {
                Pager = new PageParam()
                {
                    PageSize = 100
                },

                Expired = false,
                RetryFailed = true
            };

            var query = new PagingQuery<PushRecord, PushRecordQueryParameter>(parameter);

            // create progress bar
            var progress = context.WriteProgressBar();

            var total = _pushRecordRepository.Count(parameter.SatisfiedBy());

            context.WriteLine($"待推送记录共{total}个。");

            if (total == 0) return;

            do
            {
                try
                {
                    var records = _pushRecordRepository.FindPage(query);

                    foreach (var record in records)
                    {
                        if (!_providerCache.ContainsKey(record.PlatformId))
                        {
                            // 平台未配置/未启用：同样按失败落账计数，避免无 Provider 记录无限轮询
                            record.ApplyPushFailure();
                            continue;
                        }

                        var provider = _providerCache[record.PlatformId];

                        provider.SetPerformContext(context); // 控制台输出必须提前

                        if (provider.Push(record))
                            record.State = PushState.Succeed;
                        else
                            record.ApplyPushFailure(); // State=Failed + 失败计数递增（达上限终态，不再重投）
                    }

                    _pushRecordRepository.UpdateRange(records);

                    context.WriteLine($"本次处理{records.Count}记录。");
                }
                catch (Exception e)
                {
                    context.WriteLine(e.Message);
                }

                parameter.Pager.Page++;

                // update value for previously created progress bar
                if (parameter.Pager.GetSkipCount() >= total)
                {
                    progress.SetValue(100);
                }
                else
                {
                    progress.SetValue(parameter.Pager.GetSkipCount() * 100 / total);
                }
            } while (parameter.Pager.GetSkipCount() < total);
        }
    }
}
