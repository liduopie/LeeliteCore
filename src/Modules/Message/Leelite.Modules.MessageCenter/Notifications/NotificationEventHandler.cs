using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Framework.Domain.Command;
using Leelite.Framework.Domain.Event;
using Leelite.Framework.Service.Commands;
using Leelite.Modules.MessageCenter.Dtos.MessageDtos;
using Leelite.Modules.MessageCenter.Models.MessageAgg;
using Leelite.Modules.MessageCenter.Repositories;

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
        private readonly IMessageTypeRepository _messageTypeRepository;

        public NotificationEventHandler(ICommandBus commandBus, IMessageTypeRepository messageTypeRepository)
        {
            _commandBus = commandBus;
            _messageTypeRepository = messageTypeRepository;
        }

        public Task Handle(TEvent notification, CancellationToken cancellationToken)
        {
            var request = new MessageCreateRequest
            {
                UserId = notification.UserId,
                MessageTypeId = notification.MessageTypeId,
                Title = notification.Title,
                Description = notification.Description,
                CreateTime = DateTime.UtcNow,
            };

            // 按消息类型的有效天数计算过期时间，否则 DeleteExpiredMessageJob 会把
            // ExpirationTime 为默认值的站内信当过期行清理（站内信寿命退化为一个 cron 窗口）。
            // 类型不存在（未播种/被停用后删除）时保持默认值，交由既有查询语义处理。
            var messageType = _messageTypeRepository.Find(c => c.Id == notification.MessageTypeId).FirstOrDefault();

            if (messageType != null)
            {
                request.ExpirationTime = DateTime.UtcNow.AddDays(messageType.ValidDays);
            }

            var command = new CreateCommand<MessageCreateRequest, MessageDto, Message, long>(request);

            return _commandBus.SendAsync(command, cancellationToken);
        }
    }
}
