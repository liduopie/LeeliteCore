using System;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Core.Messaging;
using Leelite.Framework.Domain.Event;
using Leelite.Framework.Domain.UnitOfWork;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace Leelite.Framework.XUnitTest
{
    /// <summary>
    /// 领域事件总线行为验证：工作单元激活时登记、提交后分发；无事务时立即分发。
    /// </summary>
    public class DomainEventBusUnitTest
    {
        public class OrderShippedEvent : IDomainEvent
        {
            public Guid Id { get; set; }
            public DateTime EventTime { get; set; }
        }

        public class OrderShippedHandler : IDomainEventHandler<OrderShippedEvent>
        {
            public static int HandledCount;

            public Task Handle(OrderShippedEvent notification, CancellationToken cancellationToken)
            {
                HandledCount++;
                return Task.CompletedTask;
            }
        }

        private static (IServiceProvider Provider, IUnitOfWork UnitOfWork) BuildProvider()
        {
            var services = new ServiceCollection();
            // MessageConvention 在生产中按全部实现接口注册，此处对齐分发器的解析键
            services.AddTransient<INotificationHandler<OrderShippedEvent>, OrderShippedHandler>();
            services.AddScoped<IMessageDispatcher, MessageDispatcher>();
            services.AddScoped<IUnitOfWork>(sp => new Leelite.Framework.Domain.UnitOfWork.EFUnitOfWork(sp.GetRequiredService<IMessageDispatcher>()));
            var provider = services.BuildServiceProvider();
            return (provider, provider.GetRequiredService<IUnitOfWork>());
        }

        [Fact]
        public async Task 无事务上下文时_立即分发()
        {
            OrderShippedHandler.HandledCount = 0;
            var (provider, _) = BuildProvider();
            var bus = new DomainEventBus(
                provider.GetRequiredService<IMessageDispatcher>(),
                provider.GetRequiredService<IUnitOfWork>());

            await bus.PublishAsync(new OrderShippedEvent());

            Assert.Equal(1, OrderShippedHandler.HandledCount);
        }

        [Fact]
        public async Task 工作单元激活时_仅登记不分发()
        {
            OrderShippedHandler.HandledCount = 0;
            var (provider, unitOfWork) = BuildProvider();
            var bus = new DomainEventBus(
                provider.GetRequiredService<IMessageDispatcher>(),
                unitOfWork);

            unitOfWork.Begin();

            await bus.PublishAsync(new OrderShippedEvent());

            // 事务提交前事件不得扩散
            Assert.Equal(0, OrderShippedHandler.HandledCount);
            Assert.Single(unitOfWork.Events);
        }

        [Fact]
        public async Task 工作单元提交后_统一分发()
        {
            OrderShippedHandler.HandledCount = 0;
            var (provider, unitOfWork) = BuildProvider();
            var bus = new DomainEventBus(
                provider.GetRequiredService<IMessageDispatcher>(),
                unitOfWork);

            unitOfWork.Begin();
            await bus.PublishAsync(new OrderShippedEvent());
            await bus.PublishAsync(new OrderShippedEvent());

            unitOfWork.Commit();

            Assert.Equal(2, OrderShippedHandler.HandledCount);
        }
    }
}
