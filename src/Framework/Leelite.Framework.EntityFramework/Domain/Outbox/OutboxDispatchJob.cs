using Hangfire.Server;

using Leelite.Core.BackgroundJob;

namespace Leelite.Framework.EntityFramework.Domain.Outbox
{
    /// <summary>
    /// 事件发件箱投递任务（每分钟扫描重试分发失败的事件）。
    /// </summary>
    [RecurringJob("*/1 * * * *", RecurringJobId = "领域事件发件箱投递", Queue = HangfireQueues.Framework)]
    public class OutboxDispatchJob : IRecurringJob
    {
        private readonly IOutboxDispatcher _dispatcher;

        public OutboxDispatchJob(IOutboxDispatcher dispatcher)
        {
            _dispatcher = dispatcher;
        }

        public void Execute(PerformContext context)
        {
            // 服务器停机令牌透传给投递器（F2）：停机/作业中止时在批取前退出
            // 当前一轮（重启后 re-queue/下轮 cron 补上）
            _dispatcher.DispatchPendingAsync(cancellationToken: context.CancellationToken.ShutdownToken)
                .GetAwaiter().GetResult();
        }
    }
}
