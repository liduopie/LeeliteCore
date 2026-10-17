using System;
using System.Collections.Generic;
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
        /// 提交工作单元；提交成功后分发收集的领域事件
        /// </summary>
        void Commit();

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
