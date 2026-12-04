using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Core.Messaging;
using Leelite.Framework.EntityFramework.Domain.Outbox;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace Leelite.Framework.XUnitTest
{
    /// <summary>
    /// 事件发件箱行为验证：分发失败落库、重试成功移除、超过次数不再重试。
    /// </summary>
    public class OutboxDispatcherUnitTest
    {
        public class PaymentFailedEvent : INotification
        {
            public string OrderNo { get; set; }
        }

        private class FailingHandler : INotificationHandler<PaymentFailedEvent>
        {
            public static int HandledCount;
            public static bool ShouldFail = true;

            public Task Handle(PaymentFailedEvent notification, CancellationToken cancellationToken)
            {
                HandledCount++;
                if (ShouldFail) throw new InvalidOperationException("模拟投递失败");
                return Task.CompletedTask;
            }
        }

        private static OutboxContext BuildContext()
        {
            var options = new DbContextOptionsBuilder<OutboxContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            return new OutboxContext(options);
        }

        private static IServiceProvider BuildProvider(OutboxContext context)
        {
            var services = new ServiceCollection();
            services.AddTransient<INotificationHandler<PaymentFailedEvent>, FailingHandler>();
            services.AddScoped<IMessageDispatcher, MessageDispatcher>();
            services.AddSingleton(context);
            services.AddScoped<IOutboxDispatcher, OutboxDispatcher>();
            return services.BuildServiceProvider();
        }

        [Fact]
        public async Task 分发失败的事件落入发件箱()
        {
            FailingHandler.HandledCount = 0;
            FailingHandler.ShouldFail = true;
            var context = BuildContext();
            var provider = BuildProvider(context);
            var dispatcher = provider.GetRequiredService<IMessageDispatcher>();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => dispatcher.Publish(new PaymentFailedEvent { OrderNo = "SO-001" }));

            var outbox = provider.GetRequiredService<IOutboxDispatcher>();
            await outbox.EnqueueAsync(new PaymentFailedEvent { OrderNo = "SO-001" }, "模拟投递失败");

            Assert.Equal(1, await context.EventOutbox.CountAsync());
        }

        [Fact]
        public async Task 重试成功后移除记录()
        {
            FailingHandler.HandledCount = 0;
            FailingHandler.ShouldFail = false;
            var context = BuildContext();
            var provider = BuildProvider(context);
            var outbox = provider.GetRequiredService<IOutboxDispatcher>();

            await outbox.EnqueueAsync(new PaymentFailedEvent { OrderNo = "SO-002" }, "首次失败");
            Assert.Equal(1, await context.EventOutbox.CountAsync());

            // 处理器已恢复，重试应成功并清空发件箱
            var dispatched = await outbox.DispatchPendingAsync();

            Assert.Equal(1, dispatched);
            Assert.Equal(0, await context.EventOutbox.CountAsync());
            Assert.True(FailingHandler.HandledCount >= 1);
        }

        [Fact]
        public async Task 持续失败累计次数_超过上限不再重试()
        {
            FailingHandler.HandledCount = 0;
            FailingHandler.ShouldFail = true;
            var context = BuildContext();
            var provider = BuildProvider(context);
            var outbox = provider.GetRequiredService<IOutboxDispatcher>();

            await outbox.EnqueueAsync(new PaymentFailedEvent { OrderNo = "SO-003" }, "持续失败");

            for (var i = 0; i < 12; i++)
            {
                await outbox.DispatchPendingAsync(maxTryCount: 10);
            }

            var entry = await context.EventOutbox.SingleAsync();
            Assert.Equal(10, entry.TryCount);
            Assert.NotNull(entry.LastError);
        }

        /// <summary>
        /// 预取消令牌（F2 规格 4）：DispatchPendingAsync 在批取前抛取消异常——
        /// 零投递（处理器未触达）、发件箱表未变（TryCount 不推进、记录不移除）。
        /// </summary>
        [Fact]
        public async Task 预取消令牌_批取前抛取消_零投递_发件箱未变()
        {
            FailingHandler.HandledCount = 0;
            FailingHandler.ShouldFail = false;
            var context = BuildContext();
            var provider = BuildProvider(context);
            var outbox = provider.GetRequiredService<IOutboxDispatcher>();

            await outbox.EnqueueAsync(new PaymentFailedEvent { OrderNo = "SO-004" }, "首次失败");
            Assert.Equal(1, await context.EventOutbox.CountAsync());

            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAsync<OperationCanceledException>(
                () => outbox.DispatchPendingAsync(cancellationToken: cts.Token));

            // 零投递：记录未被动（TryCount 不推进）、处理器未触达
            var entry = await context.EventOutbox.SingleAsync();
            Assert.Equal(0, entry.TryCount);
            Assert.Null(entry.LastTryAt);
            Assert.Equal(0, FailingHandler.HandledCount);
        }
    }
}
