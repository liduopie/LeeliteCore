using System;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Framework.Domain.Command;
using Leelite.Framework.Domain.Event;
using Leelite.Framework.Service.Commands;
using Leelite.Modules.MessageCenter.Dtos.MessageDtos;
using Leelite.Modules.MessageCenter.Models.MessageAgg;
using Leelite.Modules.MessageCenter.Notifications;

using Xunit;

namespace Leelite.Framework.XUnitTest
{
    /// <summary>
    /// 通知桥接验证：实现 INotificationEvent 的领域事件被转换为站内消息创建命令。
    /// </summary>
    public class NotificationBridgeUnitTest
    {
        public class OrderShippedNotification : IDomainEvent, INotificationEvent
        {
            public Guid Id { get; set; }
            public DateTime EventTime { get; set; }
            public long UserId { get; set; }
            public int MessageTypeId { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
        }

        private class SpyCommandBus : ICommandBus
        {
            public object LastCommand;

            public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default)
            {
                LastCommand = command;
                return Task.FromResult(default(TResult));
            }
        }

        [Fact]
        public async Task 通知事件转换为消息创建命令()
        {
            var spy = new SpyCommandBus();
            var handler = new NotificationEventHandler<OrderShippedNotification>(spy);

            await handler.Handle(new OrderShippedNotification
            {
                UserId = 42,
                MessageTypeId = 3,
                Title = "订单已发货",
                Description = "您的订单 SO-001 已发货",
            }, CancellationToken.None);

            var command = Assert.IsType<CreateCommand<MessageCreateRequest, MessageDto, Message, long>>(spy.LastCommand);

            Assert.Equal(42, command.Source.UserId);
            Assert.Equal(3, command.Source.MessageTypeId);
            Assert.Equal("订单已发货", command.Source.Title);
            Assert.Equal("您的订单 SO-001 已发货", command.Source.Description);
        }
    }
}
