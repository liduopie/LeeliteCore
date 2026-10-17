using System.Threading;
using System.Threading.Tasks;

using Leelite.Core.Messaging;
using Leelite.Framework.Domain.UnitOfWork;

namespace Leelite.Framework.Domain.Event
{
    /// <summary>
    /// 领域事件总线：工作单元激活时登记事件（事务提交后统一分发），
    /// 无事务上下文时退化为立即分发。
    /// </summary>
    public class DomainEventBus : IDomainEventBus
    {
        private readonly IMessageDispatcher _dispatcher;
        private readonly IUnitOfWork _unitOfWork;

        public DomainEventBus(IMessageDispatcher dispatcher, IUnitOfWork unitOfWork)
        {
            _dispatcher = dispatcher;
            _unitOfWork = unitOfWork;
        }

        public async Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default) where TEvent : IDomainEvent
        {
            if (_unitOfWork is { IsActive: true })
            {
                // 事务提交前仅登记，避免事务回滚后事件已扩散
                _unitOfWork.AddEvent(@event);
                return;
            }

            await _dispatcher.Publish(@event, cancellationToken);
        }
    }
}
