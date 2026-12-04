using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Core.Messaging;
using Leelite.Framework.Domain.Context;
using Leelite.Framework.EntityFramework.Domain.Outbox;

using Microsoft.Extensions.Logging;

namespace Leelite.Framework.Domain.UnitOfWork
{
    public class EFUnitOfWork : IUnitOfWork
    {
        private readonly IsolationLevel _isolationLevel;
        private readonly IDictionary<DbConnection, IList<IContext>> _storage = new Dictionary<DbConnection, IList<IContext>>();

        private readonly IList<IDbContext> contexts = new List<IDbContext>();

        private readonly IList<object> events = new List<object>();

        // 嵌套深度：Begin 已激活时加一，内层 Commit 减一，最外层 Commit 才真正提交
        private int _nestedCount;

        // 当前事务引用：Begin 时由首个 context 创建，其余 context 经 UseTransaction 共享
        private DbTransaction _currentTransaction;

        private readonly IMessageDispatcher _dispatcher;

        private readonly IOutboxDispatcher _outboxDispatcher;

        // 可选日志器（经 ILoggerFactory 注入，裸 ILogger 默认不在 DI 注册）；
        // 用于记录 Rollback 时被吞掉的单个 context 回滚异常
        private readonly ILogger _logger;

        // 供 DI 构造选择使用：生产注册为 AddScoped<IUnitOfWork, EFUnitOfWork>()，
        // 容器挑选参数可全部满足的最长构造。IsolationLevel 重载的 isolationLevel
        // 参数未注册且无默认值，不可满足，不参与构造选择；本构造若缺 loggerFactory
        // 参数，容器将选中两参构造，logger 恒为 null
        public EFUnitOfWork(IMessageDispatcher dispatcher, IOutboxDispatcher outboxDispatcher = null, ILoggerFactory loggerFactory = null)
            : this(IsolationLevel.ReadCommitted, dispatcher, outboxDispatcher, loggerFactory) { }

        public EFUnitOfWork(IsolationLevel isolationLevel, IMessageDispatcher dispatcher = null, IOutboxDispatcher outboxDispatcher = null, ILoggerFactory loggerFactory = null)
        {
            Id = Guid.NewGuid();
            _isolationLevel = isolationLevel;
            _dispatcher = dispatcher;
            _outboxDispatcher = outboxDispatcher;
            _logger = loggerFactory?.CreateLogger("Leelite.Framework.Domain.UnitOfWork.EFUnitOfWork");
        }

        /// <inheritdoc/>
        public Guid Id { get; }

        /// <inheritdoc/>
        public bool IsActive { get; private set; }

        /// <inheritdoc/>
        public void Begin()
        {
            // 嵌套进入：不开新事务，只增加嵌套深度
            if (IsActive)
            {
                _nestedCount++;
                return;
            }

            // fail-fast：没有 context 时无法开启事务。此前版本静默把 IsActive
            // 置 true 空转，掩盖了后台路径"看似有事务、实际逐条独立提交"的问题
            if (contexts.Count == 0)
            {
                throw new InvalidOperationException(
                    $"工作单元（Id: {Id}）没有已注册的 DbContext，无法开启事务。" +
                    "后台路径需在同一个作用域内先解析仓储（仓储构造时会 Register），再开启事务；" +
                    "推荐用 IUnitOfWork.ExecuteAsync 包裹需要事务的业务动作。");
            }

            // 前提：所有已注册 context 共享同一个底层连接（同一数据库的多个
            // DbContext 实例挂同一连接）。首个 context 开事务，其余 context
            // UseTransaction 挂到同一事务对象上参与同一次提交/回滚；跨独立
            // 连接的多库事务不受支持（需要分布式事务，超出本实现范围）。
            // 中途失败（后续 context 挂事务抛出）时自清理：首个 context 已开的
            // 事务在这里收回，而不是把半初始化状态留给调用方靠 Rollback() 兜底
            try
            {
                foreach (var item in contexts)
                {
                    if (_currentTransaction == default)
                    {
                        _currentTransaction = item.BeginTransaction(_isolationLevel);
                    }
                    else
                    {
                        item.UseTransaction(_currentTransaction);
                    }
                }
            }
            catch
            {
                // 收回已开事务并重置状态（此时 IsActive 尚未置 true，Rollback
                // 靠事务引用非空继续遍历），原异常保留栈重抛
                Rollback();

                throw;
            }

            _nestedCount = 0;
            IsActive = true;
        }

        /// <inheritdoc/>
        public void Commit()
        {
            // 未激活（尚未 Begin / 已提交 / 已回滚）时提交是对无事务 context 的
            // 误操作——嵌套语义没有保存点，内层失败已回滚整个工作单元后外层
            // 若吞掉内层异常继续提交，会在这里以 NoActiveTransaction 失败，
            // 错误不指向根因，因此 fail-fast 指明真实原因
            if (!IsActive)
            {
                throw new InvalidOperationException(
                    $"工作单元（Id: {Id}）未激活（尚未 Begin 或已提交/回滚），不能提交。" +
                    "嵌套事务无保存点：内层失败会回滚整个工作单元，外层不得吞掉内层异常后继续提交。");
            }

            // 嵌套提交：内层只减计数不动事务，由最外层统一提交
            if (_nestedCount > 0)
            {
                _nestedCount--;
                return;
            }

            try
            {
                foreach (var item in contexts)
                {
                    item.CommitTransaction();
                }
            }
            catch
            {
                // 提交失败即终止：统一走 Rollback 收回全部 context 的事务。
                // EF Core 提交失败可能不清 CurrentTransaction，逐 context 手写回滚
                // 无保护时单个回滚异常会顶掉原始提交异常并阻断其余 context 回滚；
                // Rollback 自身幂等（可在此前的部分回滚后安全重复调用）
                Rollback();

                // 保留原始异常栈（throw ex 会重置栈并掩盖真实失败点）
                throw;
            }
            finally
            {
                IsActive = false;
            }

            _currentTransaction = null;

            // 事务提交成功后分发领域事件；分发失败不再影响已提交的业务
            DispatchEvents();
        }

        /// <inheritdoc/>
        public void Rollback()
        {
            // 幂等短路：切面异常路径与 ExecuteAsync 异常路径可能先后对同一 UoW
            // 回滚，未激活（从未 Begin / 已提交 / 已回滚）且无未收回事务时直接返回。
            // 注意不能只看 IsActive：Begin 中途失败时 IsActive 为 false 但
            // _currentTransaction 非空（首个 context 的事务待收回），必须继续遍历
            if (_currentTransaction is null && !IsActive)
            {
                return;
            }

            foreach (var item in contexts)
            {
                try
                {
                    item.RollbackTransaction();
                }
                catch (Exception ex)
                {
                    // 单个 context 回滚失败（如连接中断、事务状态异常）不阻断
                    // 其余 context 回滚，但回滚失败意味着该 context 的数据终态
                    // 未知，必须以 Error 级别留下可观测痕迹而非静默吞掉
                    _logger?.LogError(ex, "工作单元（Id: {UnitOfWorkId}）回滚时单个 context 回滚失败：{ErrorMessage}", Id, ex.Message);
                }
            }

            // 回滚后关联变更未落库，已收集的领域事件作废，防止后续提交误分发
            events.Clear();

            _nestedCount = 0;
            _currentTransaction = null;
            IsActive = false;
        }

        /// <inheritdoc/>
        public async Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Begin 放进 try：Begin 自身已对中途失败做清理，这里的 catch 覆盖
            // action 与 Commit 的失败路径（Commit 内部失败时已回滚过一次，
            // Rollback 幂等可安全重复调用）
            try
            {
                Begin();

                await action(cancellationToken);
                Commit();
            }
            catch
            {
                Rollback();

                // 保留原始异常栈重抛
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                Begin();

                var result = await action(cancellationToken);
                Commit();
                return result;
            }
            catch
            {
                Rollback();

                throw;
            }
        }

        /// <inheritdoc/>
        public void Register(IDbContext context)
        {
            // 防重复：scoped 生命周期下服务与其依赖（如 CommandHandler 解析的
            // handler）拿到的是同一个 DbContext 实例，Contains 命中即跳过；重复
            // 条目会让 Commit 对已提交的 context 再次 CommitTransaction 而抛异常
            if (!contexts.Contains(context))
            {
                contexts.Add(context);

                // 工作单元已激活：迟到的 context 经 UseTransaction 挂到当前事务上，
                // 参与同一次提交/回滚。这个分支只对「方法体内解析出的不同 DbContext
                // 实例」生效（同实例已在列表里、走上面的 Contains 跳过）。失败模式
                // （异常发生在调用方的 EFRepository 构造函数中，fail-fast）：EF Core
                // 校验事务连接归属——context 挂在不同连接上时 UseTransaction 抛
                // TransactionAssociatedWithDifferentConnection（EF Core 的消息资源名，
                // InvalidOperationException 的一种）。注意 context 已有自己的活动
                // 事务时 EF Core 并不抛 TransactionAlreadyStarted——UseTransaction
                // 会静默用共享事务替换该 context 的 CurrentTransaction（旧事务引用
                // 被丢弃）；TransactionAlreadyStarted 只由 BeginTransaction 路径抛出
                // （同连接已有活动事务时再 Begin 即抛）。当前实现不对「静默替换」
                // fail-fast：检测它需要 IDbContext 暴露当前事务，属行为改动，本任务
                // 不做；不同连接的显式异常刻意不吞——静默无事务比显式失败更难排查
                if (IsActive && _currentTransaction != null)
                {
                    context.UseTransaction(_currentTransaction);
                }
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
