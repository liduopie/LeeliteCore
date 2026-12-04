using Hangfire;
using Hangfire.Annotations;
using Hangfire.Server;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using TimeZoneConverter;

namespace Leelite.Core.BackgroundJob.Services
{
    /// <summary>
    /// 任务自动注册服务。一次性注册（启动时校验 + 写入 RecurringJob 存储），
    /// 无长运行语义，故直接实现 <see cref="IHostedService"/> 而非
    /// <see cref="BackgroundService"/>：后者（.NET 10）经 Task.Run 派发
    /// ExecuteAsync，StartAsync 永不抛异常，校验违规只会落在 ExecuteTask
    /// 上由宿主异步停机（进程以正常退出码结束），配置错误将不被启动流程感知。
    /// </summary>
    public class JobsService : IHostedService
    {
        // TODO: 一次性任务没有实现自动注册
        private readonly IBackgroundJobClient _backgroundJobs;
        private readonly IRecurringJobManager _recurringJobs;
        private readonly ILogger<JobsService> _logger;
        private readonly IEnumerable<IRecurringJob> _jobs;
        private readonly HangfireOptions _hangfireOptions;

        public JobsService(
           [NotNull] IBackgroundJobClient backgroundJobs,
           [NotNull] IRecurringJobManager recurringJobs,
           [NotNull] ILogger<JobsService> logger,
           IEnumerable<IRecurringJob> jobs,
           [NotNull] IOptions<HangfireOptions> hangfireOptions)
        {
            _backgroundJobs = backgroundJobs ?? throw new ArgumentNullException(nameof(backgroundJobs));
            _recurringJobs = recurringJobs ?? throw new ArgumentNullException(nameof(recurringJobs));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _jobs = jobs;
            _hangfireOptions = hangfireOptions?.Value ?? throw new ArgumentNullException(nameof(hangfireOptions));
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            var jobDeclarations = CollectJobDeclarations();

            // 队列校验先于注册整体执行，且故意不进下方 try/catch：
            // 那是注册阶段的容错（吞异常只记日志），不能用来掩盖配置错误。
            // IHostedService.StartAsync 同步抛出 → Host.StartAsync 默认串行启动
            // （ServicesStartConcurrently=false），首个异常即中止后续服务启动并
            // 原样重抛——宿主启动失败，漏配在启动时暴露。
            // EnableServer = false 的宿主不消费任何队列，Queues 对它没有意义——
            // 跳过校验，否则消费型宿主的收窄队列配置会让这类宿主启动失败。
            if (_hangfireOptions.EnableServer)
            {
                ValidateJobQueues(jobDeclarations, _hangfireOptions.Queues);
            }

            try
            {
                foreach (var (jobType, attr) in jobDeclarations)
                {
                    var method = jobType.GetMethod("Execute", new Type[] { typeof(PerformContext) });
                    var jobInfo = new Hangfire.Common.Job(method, new object[] { null });

                    if (attr.Enabled)
                        _recurringJobs.AddOrUpdate(attr.RecurringJobId, jobInfo, attr.Cron, TZConvert.GetTimeZoneInfo(attr.TimeZone), attr.Queue);
                    else
                        _recurringJobs.RemoveIfExists(attr.RecurringJobId);
                }
            }
            catch (Exception e)
            {
                // 异常重载：异常与堆栈随日志记录（此前异常被当格式参数丢弃，CA2017）
                _logger.LogError(e, "An exception occurred while creating recurring jobs.");
            }

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            // 一次性注册，无资源需要释放
            return Task.CompletedTask;
        }

        /// <summary>
        /// 收集全部声明了 <see cref="RecurringJobAttribute"/> 的定时任务（类型 + 特性）。
        /// </summary>
        private List<(Type JobType, RecurringJobAttribute Attribute)> CollectJobDeclarations()
        {
            var declarations = new List<(Type, RecurringJobAttribute)>();

            foreach (var job in _jobs)
            {
                var jobType = job.GetType();

                var attr = jobType.GetCustomAttribute<RecurringJobAttribute>();
                if (attr == null) continue;

                declarations.Add((jobType, attr));
            }

            return declarations;
        }

        /// <summary>
        /// 定时任务队列校验纯函数（公开以便单测）：只校验 <see cref="RecurringJobAttribute.Enabled"/>
        /// 的任务，其 <see cref="RecurringJobAttribute.Queue"/> 必须在 <paramref name="allowedQueues"/>
        /// （本宿主监听的队列，配置键 <c>Hangfire:Queues</c>）内。违规全部收集后一次性抛出，
        /// 消息列出类型名、RecurringJobId、队列名并指明配置键与修法。
        /// </summary>
        public static void ValidateJobQueues(
            IEnumerable<(Type JobType, RecurringJobAttribute Attribute)> jobs,
            IReadOnlyCollection<string> allowedQueues)
        {
            var violations = new List<string>();

            foreach (var (jobType, attr) in jobs)
            {
                // Disabled 的任务只执行 RemoveIfExists，不消费队列，无需校验
                if (!attr.Enabled) continue;

                if (!allowedQueues.Contains(attr.Queue, StringComparer.Ordinal))
                {
                    violations.Add($"  - JobType: {jobType.FullName}, RecurringJobId: \"{attr.RecurringJobId}\", Queue: \"{attr.Queue}\"");
                }
            }

            if (violations.Count == 0) return;

            var message = new StringBuilder()
                .AppendLine("Some enabled recurring jobs declare queues that are not served by this host.")
                .AppendLine($"Add the missing queue names to configuration key \"{HangfireOptions.SectionName}:{nameof(HangfireOptions.Queues)}\", or change the RecurringJobAttribute.Queue of the jobs listed below.")
                .AppendLine("Violations:")
                .Append(string.Join(Environment.NewLine, violations));

            throw new InvalidOperationException(message.ToString());
        }
    }
}
