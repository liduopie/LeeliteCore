using System.Threading;
using System.Threading.Tasks;

using Leelite.Core.Messaging;

namespace Leelite.Framework.Domain.Event
{
    public class DomainEventBus : IDomainEventBus
    {
        private readonly IMessageDispatcher _dispatcher;

        public DomainEventBus(IMessageDispatcher dispatcher)
        {
            _dispatcher = dispatcher;
        }

        public async Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default) where TEvent : IDomainEvent
        {
            await _dispatcher.Publish(@event, cancellationToken);
        }

        public void Subscribe<TEvent>(TEvent @event, IDomainEventHandler<IDomainEvent> handler) where TEvent : IDomainEvent
        {

        }
    }
}
