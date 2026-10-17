using System.Threading;
using System.Threading.Tasks;

namespace Leelite.Core.Messaging
{
    /// <summary>
    /// 多播消息（领域事件）处理器。
    /// </summary>
    /// <typeparam name="TNotification">消息类型</typeparam>
    public interface INotificationHandler<in TNotification> where TNotification : INotification
    {
        /// <summary>
        /// 处理消息。
        /// </summary>
        Task Handle(TNotification notification, CancellationToken cancellationToken);
    }
}
