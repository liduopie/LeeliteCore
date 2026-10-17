using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;

using Leelite.Core.Messaging;
using Leelite.Framework.Domain.Context;

namespace Leelite.Framework.Domain.UnitOfWork
{
    public class EFUnitOfWork : IUnitOfWork
    {
        private readonly IsolationLevel _isolationLevel;
        private readonly IDictionary<DbConnection, IList<IContext>> _storage = new Dictionary<DbConnection, IList<IContext>>();

        private readonly IList<IDbContext> contexts = new List<IDbContext>();

        private readonly IList<object> events = new List<object>();

        private readonly IMessageDispatcher _dispatcher;

        public EFUnitOfWork(IMessageDispatcher dispatcher) : this(IsolationLevel.ReadCommitted, dispatcher) { }

        public EFUnitOfWork(IsolationLevel isolationLevel, IMessageDispatcher dispatcher = null)
        {
            Id = Guid.NewGuid();
            _isolationLevel = isolationLevel;
            _dispatcher = dispatcher;
        }

        /// <inheritdoc/>
        public Guid Id { get; }

        /// <inheritdoc/>
        public bool IsActive { get; private set; }

        /// <inheritdoc/>
        public void Begin()
        {
            DbTransaction transaction = default;

            foreach (var item in contexts)
            {
                if (transaction == default)
                    transaction = item.BeginTransaction(_isolationLevel);
                else
                    item.UseTransaction(transaction);
            }

            IsActive = true;
        }

        /// <inheritdoc/>
        public void Commit()
        {
            try
            {
                foreach (var item in contexts)
                {
                    item.CommitTransaction();
                }
            }
            catch (Exception ex)
            {

                foreach (var item in contexts)
                {
                    item.RollbackTransaction();
                }

                throw ex;
            }
            finally
            {
                IsActive = false;
            }

            // 事务提交成功后分发领域事件；分发失败不再影响已提交的业务
            DispatchEvents();
        }

        /// <inheritdoc/>
        public void Register(IDbContext context)
        {
            contexts.Add(context);
        }

        /// <inheritdoc/>
        public void AddEvent(object @event)
        {
            events.Add(@event);
        }

        /// <inheritdoc/>
        public IReadOnlyList<object> TakeEvents()
        {
            var taken = new List<object>(events);
            events.Clear();
            return taken;
        }

        /// <inheritdoc/>
        public IReadOnlyList<object> Events => new List<object>(events).AsReadOnly();

        private void DispatchEvents()
        {
            var pending = TakeEvents();

            if (pending.Count == 0 || _dispatcher is null)
            {
                return;
            }

            foreach (var @event in pending)
            {
                try
                {
                    // 领域事件均为多播消息；同步等待保证处理器按登记顺序执行
                    _dispatcher.Publish(@event).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    // 事件分发失败不回滚已提交事务，由调用方日志暴露（可靠性由 Outbox 阶段解决）
                    throw new InvalidOperationException($"领域事件分发失败：{@event.GetType().Name}", ex);
                }
            }
        }
    }
}
