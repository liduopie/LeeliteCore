using System.Threading;
using System.Threading.Tasks;

namespace Leelite.Framework.Domain.Event
{
    /// <summary>
    /// Defines interface of the event bus.
    /// </summary>
    public interface IDomainEventBus
    {
        /// <summary>
        /// Publish the specified event.
        /// 工作单元激活时登记到事务（提交后分发），否则立即分发。
        /// </summary>
        /// <returns>The publish.</returns>
        /// <param name="event">Event.</param>
        /// <typeparam name="TEvent">The 1st type parameter.</typeparam>
        Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default) where TEvent : IDomainEvent;
    }
}
