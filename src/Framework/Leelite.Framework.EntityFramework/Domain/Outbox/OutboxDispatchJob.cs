using Hangfire.Server;

using Leelite.Core.BackgroundJob;

namespace Leelite.Framework.EntityFramework.Domain.Outbox
{
    /// <summary>
    /// 事件发件箱投递任务（每分钟扫描重试分发失败的事件）。
    /// </summary>
    [RecurringJob("*/1 * * * *", RecurringJobId = "领域事件发件箱投递")]
    public class OutboxDispatchJob : IRecurringJob
    {
        private readonly IOutboxDispatcher _dispatcher;

        public OutboxDispatchJob(IOutboxDispatcher dispatcher)
        {
            _dispatcher = dispatcher;
        }

        public void Execute(PerformContext context)
        {
            _dispatcher.DispatchPendingAsync().GetAwaiter().GetResult();
        }
    }
}
