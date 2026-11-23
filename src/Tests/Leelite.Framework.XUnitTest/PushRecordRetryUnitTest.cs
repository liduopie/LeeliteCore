using System;
using System.Collections.Generic;
using System.Linq;

using Leelite.Framework.Data.Query.Paging;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.MessageCenter.Dtos.PushRecordDtos;
using Leelite.Modules.MessageCenter.Models.PushRecordAgg;

using Xunit;

namespace Leelite.Framework.XUnitTest
{
    /// <summary>
    /// PushState 重试机制验证：失败落账计数递增；Failed 且 RetriesNum&lt;MaxRetryCount 可重投；
    /// 达上限（3 次）后终态不再轮询（B5 框架收尾，B2 SMSAli 失败语义同族）。
    /// </summary>
    public class PushRecordRetryUnitTest
    {
        private static PushRecord NewRecord(PushState state, int retriesNum)
        {
            return new PushRecord
            {
                State = state,
                RetriesNum = retriesNum,
                ExpirationTime = DateTime.UtcNow.AddDays(7) // 未过期
            };
        }

        /// <summary>失败落账：State=Failed 且 RetriesNum 逐次递增。</summary>
        [Fact]
        public void ApplyPushFailure_IncrementsRetriesNum()
        {
            var record = NewRecord(PushState.Waiting, 0);

            record.ApplyPushFailure();

            Assert.Equal(PushState.Failed, record.State);
            Assert.Equal(1, record.RetriesNum);

            record.ApplyPushFailure();

            Assert.Equal(PushState.Failed, record.State);
            Assert.Equal(2, record.RetriesNum);
        }

        /// <summary>重试上限：累计失败达 MaxRetryCount 后终态（Retryable=false，不再重置重投）。</summary>
        [Fact]
        public void RetryLimit_TerminalState_AfterMaxRetries()
        {
            var record = NewRecord(PushState.Waiting, 0);

            // 前两轮失败仍未达上限，可重投
            record.ApplyPushFailure();
            Assert.True(record.Retryable);

            record.ApplyPushFailure();
            Assert.True(record.Retryable);

            // 第三次失败：达上限，终态
            record.ApplyPushFailure();
            Assert.Equal(PushRecord.MaxRetryCount, record.RetriesNum);
            Assert.False(record.Retryable);
        }

        /// <summary>
        /// 轮询谓词：RetryFailed 时为 Waiting OR (Failed AND RetriesNum&lt;MaxRetryCount)——
        /// 达上限 Failed 与其他状态不入选；默认参数保持旧语义（仅 States 声明状态）。
        /// </summary>
        [Fact]
        public void PollPredicate_IncludesFailedUnderLimit_ExcludesTerminal()
        {
            var records = new List<PushRecord>
            {
                NewRecord(PushState.Waiting, 0),   // 直推
                NewRecord(PushState.Failed, 2),    // 未达上限：重投
                NewRecord(PushState.Failed, PushRecord.MaxRetryCount), // 终态：排除
                NewRecord(PushState.Succeed, 0),   // 已成功：排除
                NewRecord(PushState.Stoped, 0)     // 已停止：排除
            };

            var jobParameter = new PushRecordQueryParameter
            {
                Pager = new PageParam { PageSize = 100 },
                Expired = false,
                RetryFailed = true
            };

            var polled = records.AsQueryable().Where(jobParameter.SatisfiedBy()).ToList();

            Assert.Equal(2, polled.Count);
            Assert.Contains(polled, r => r.State == PushState.Waiting);
            Assert.Contains(polled, r => r.State == PushState.Failed && r.RetriesNum < PushRecord.MaxRetryCount);
            Assert.DoesNotContain(polled, r => r.RetriesNum == PushRecord.MaxRetryCount);

            // 旧语义回归：默认 RetryFailed=false 时仅取 States 声明状态（管理查询不受影响）
            var legacyParameter = new PushRecordQueryParameter
            {
                Expired = false,
                States = new[] { PushState.Waiting }
            };

            var legacy = records.AsQueryable().Where(legacyParameter.SatisfiedBy()).ToList();

            Assert.Single(legacy);
            Assert.Equal(PushState.Waiting, legacy[0].State);
        }
    }
}
