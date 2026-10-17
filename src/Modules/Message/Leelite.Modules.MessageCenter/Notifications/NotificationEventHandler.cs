using System.Threading;
using System.Threading.Tasks;

using Leelite.Framework.Domain.Command;
using Leelite.Framework.Domain.Event;
using Leelite.Framework.Service.Commands;
using Leelite.Modules.MessageCenter.Dtos.MessageDtos;
using Leelite.Modules.MessageCenter.Models.MessageAgg;

namespace Leelite.Modules.MessageCenter.Notifications
{
    /// <summary>
    /// 通知桥接处理器：把实现 <see cref="INotificationEvent"/> 的领域事件
    /// 转为站内消息创建命令，后续通道投递由消息中心既有管线（推送策略/各通道 Provider）完成。
    /// </summary>
    public class NotificationEventHandler<TEvent> : IDomainEventHandler<TEvent>
        where TEvent : IDomainEvent, INotificationEvent
    {
        private readonly ICommandBus _commandBus;

        public NotificationEventHandler(ICommandBus commandBus)
        {
            _commandBus = commandBus;
        }

        public Task Handle(TEvent notification, CancellationToken cancellationToken)
        {
            var command = new CreateCommand<MessageCreateRequest, MessageDto, Message, long>(new MessageCreateRequest
            {
                UserId = notification.UserId,
                MessageTypeId = notification.MessageTypeId,
                Title = notification.Title,
                Description = notification.Description,
            });

            return _commandBus.SendAsync(command, cancellationToken);
        }
    }
}
