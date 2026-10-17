using System;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Core.Messaging;

using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace Leelite.Framework.XUnitTest
{
    /// <summary>
    /// 自研消息分发器行为验证（取代 MediatR 后的内核回归测试）。
    /// </summary>
    public class MessageDispatcherUnitTest
    {
        public class CreateOrderCommand : IRequest<long>
        {
            public string Name { get; set; }
        }

        public class CreateOrderHandler : IRequestHandler<CreateOrderCommand, long>
        {
            public Task<long> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
            {
                return Task.FromResult(42L);
            }
        }

        public class OrderCreatedEvent : INotification
        {
            public string Name { get; set; }
        }

        public class OrderCreatedLogger : INotificationHandler<OrderCreatedEvent>
        {
            public static int HandledCount;

            public Task Handle(OrderCreatedEvent notification, CancellationToken cancellationToken)
            {
                HandledCount++;
                return Task.CompletedTask;
            }
        }

        public class OrderCreatedNotifier : INotificationHandler<OrderCreatedEvent>
        {
            public static int HandledCount;

            public Task Handle(OrderCreatedEvent notification, CancellationToken cancellationToken)
            {
                HandledCount++;
                return Task.CompletedTask;
            }
        }

        private static IServiceProvider BuildProvider()
        {
            var services = new ServiceCollection();
            services.AddTransient<IRequestHandler<CreateOrderCommand, long>, CreateOrderHandler>();
            services.AddTransient<INotificationHandler<OrderCreatedEvent>, OrderCreatedLogger>();
            services.AddTransient<INotificationHandler<OrderCreatedEvent>, OrderCreatedNotifier>();
            services.AddScoped<IMessageDispatcher, MessageDispatcher>();
            return services.BuildServiceProvider();
        }

        [Fact]
        public async Task Send_路由到唯一处理器并返回结果()
        {
            var provider = BuildProvider();
            var dispatcher = provider.GetRequiredService<IMessageDispatcher>();

            var result = await dispatcher.Send(new CreateOrderCommand { Name = "order-1" });

            Assert.Equal(42L, result);
        }

        [Fact]
        public async Task Send_未注册处理器时抛出异常()
        {
            var services = new ServiceCollection();
            services.AddScoped<IMessageDispatcher, MessageDispatcher>();
            var dispatcher = services.BuildServiceProvider().GetRequiredService<IMessageDispatcher>();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => dispatcher.Send(new CreateOrderCommand()));
        }

        [Fact]
        public async Task Publish_广播到全部处理器()
        {
            OrderCreatedLogger.HandledCount = 0;
            OrderCreatedNotifier.HandledCount = 0;

            var provider = BuildProvider();
            var dispatcher = provider.GetRequiredService<IMessageDispatcher>();

            await dispatcher.Publish(new OrderCreatedEvent { Name = "order-1" });

            Assert.Equal(1, OrderCreatedLogger.HandledCount);
            Assert.Equal(1, OrderCreatedNotifier.HandledCount);
        }
    }
}
