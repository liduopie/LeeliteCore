using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Leelite.Framework.Domain.Context;

namespace Leelite.Framework.Domain.UnitOfWork
{
    /// <summary>
    /// 工作单元
    /// </summary>
    public interface IUnitOfWork
    {
        Guid Id { get; }

        /// <summary>
        /// 工作单元是否已激活（Begin 之后、Commit 之前）
        /// </summary>
        bool IsActive { get; }

        /// <summary>
        /// 创建工作单元
        /// </summary>
        void Begin();

        /// <summary>
        /// 提交工作单元；提交成功后分发收集的领域事件。
        /// 支持嵌套：内层 Commit 仅减少嵌套计数，最外层 Commit 才真正提交。
        /// 注意：嵌套语义是"计数"而非数据库保存点——内层失败会回滚整个工作单元
        /// （无保存点），外层不得吞掉内层异常后继续提交（未激活时 Commit 会抛
        /// InvalidOperationException）。对后续任务的约束：编排层的 action 内
        /// 不能 catch 内层失败后降级继续。
        /// 注意：Commit 成功后的事件分发失败不抛异常——先落发件箱等待重试；
        /// 仅当发件箱落库也失败才抛 InvalidOperationException（此时事务已提交，
        /// 调用方不能据异常推断已回滚，据异常重试会重复提交）；未注入发件箱
        /// 分发器时分发失败被静默吞掉（无日志）
        /// </summary>
        void Commit();

        /// <summary>
        /// 回滚工作单元：回滚所有已注册 context 的事务、作废已收集的领域事件并重置状态
        /// （嵌套计数归零、IsActive 置 false、事务引用清空）。
        /// 幂等：未激活时调用、重复调用都安全；
        /// 单个 context 回滚失败不阻断其余 context 被回滚（异常被记录）
        /// </summary>
        void Rollback();

        /// <summary>
        /// 以事务方式执行业务动作：Begin → 执行 action → Commit；
        /// 任何异常（含 Begin 中途失败）→ Rollback 后按原异常重抛（保留调用栈）。
        /// 支持嵌套（内层作为嵌套事务单元，随最外层统一提交/回滚）。
        /// 注意：嵌套是"计数"不是保存点，内层失败会回滚整个工作单元，
        /// 外层不得吞掉内层异常后继续提交
        /// </summary>
        /// <param name="action">业务动作；cancellationToken 会透传给它</param>
        /// <param name="cancellationToken">取消令牌；仅在进入时检查是否已取消，
        /// 不参与 Begin / Commit / Rollback 过程</param>
        Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default);

        /// <summary>
        /// 以事务方式执行带返回值的业务动作：Begin → 执行 action → Commit → 返回结果；
        /// 任何异常（含 Begin 中途失败）→ Rollback 后按原异常重抛（保留调用栈）
        /// </summary>
        /// <typeparam name="T">返回值类型</typeparam>
        /// <param name="action">业务动作；cancellationToken 会透传给它</param>
        /// <param name="cancellationToken">取消令牌；仅在进入时检查是否已取消，
        /// 不参与 Begin / Commit / Rollback 过程</param>
        Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default);

        /// <summary>
        /// 注册上下文到工作单元
        /// </summary>
        /// <param name="context">上下文</param>
        void Register(IDbContext context);

        /// <summary>
        /// 登记领域事件（事务提交后统一分发，避免脏事件扩散）
        /// </summary>
        void AddEvent(object @event);

        /// <summary>
        /// 取出全部已登记事件并清空收集器
        /// </summary>
        IReadOnlyList<object> TakeEvents();

        /// <summary>
        /// 当前已登记事件的只读视图（不清空）
        /// </summary>
        IReadOnlyList<object> Events { get; }
    }
}
