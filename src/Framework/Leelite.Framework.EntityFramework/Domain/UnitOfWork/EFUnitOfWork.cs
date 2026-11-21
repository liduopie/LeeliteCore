using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;

using Leelite.Core.Messaging;
using Leelite.Framework.Domain.Context;
using Leelite.Framework.EntityFramework.Domain.Outbox;

namespace Leelite.Framework.Domain.UnitOfWork
{
    public class EFUnitOfWork : IUnitOfWork
    {
        private readonly IsolationLevel _isolationLevel;
        private readonly IDictionary<DbConnection, IList<IContext>> _storage = new Dictionary<DbConnection, IList<IContext>>();

        private readonly IList<IDbContext> contexts = new List<IDbContext>();

        private readonly IList<object> events = new List<object>();

        private readonly IMessageDispatcher _dispatcher;

        private readonly IOutboxDispatcher _outboxDispatcher;

        public EFUnitOfWork(IMessageDispatcher dispatcher, IOutboxDispatcher outboxDispatcher = null) : this(IsolationLevel.ReadCommitted, dispatcher, outboxDispatcher) { }

        public EFUnitOfWork(IsolationLevel isolationLevel, IMessageDispatcher dispatcher = null, IOutboxDispatcher outboxDispatcher = null)
        {
            Id = Guid.NewGuid();
            _isolationLevel = isolationLevel;
            _dispatcher = dispatcher;
            _outboxDispatcher = outboxDispatcher;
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

                // 保留原始异常栈（throw ex 会重置栈并掩盖真实失败点）
                throw;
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
            // 防重复：同一 context 可能经多条解析路径到达（如服务构造链与
            // CommandHandler 解析的仓储注入同一 scoped 实例），重复条目会让
            // Commit 对已提交的 context 再次 CommitTransaction 而抛异常
            if (!contexts.Contains(context))
            {
                contexts.Add(context);
            }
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

            var failed = new List<(object Event, Exception Error)>();

            foreach (var @event in pending)
            {
                try
                {
                    // 领域事件均为多播消息；同步等待保证处理器按登记顺序执行
                    _dispatcher.Publish(@event).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    // 分发失败不回滚已提交事务：落发件箱等待重试，无法落库时仅记录
                    failed.Add((@event, ex));
                }
            }

            foreach (var (evt, error) in failed)
            {
                try
                {
                    _outboxDispatcher?.EnqueueAsync(evt, error.Message).GetAwaiter().GetResult();
                }
                catch (Exception enqueueError)
                {
                    throw new InvalidOperationException(
                        $"领域事件分发与发件箱落库均失败：{evt.GetType().Name}", enqueueError);
                }
            }
        }
    }
}
