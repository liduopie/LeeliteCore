using System;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Commons.Lifetime;

namespace Leelite.Modules.MultiTenant.BackgroundJobs
{
    /// <summary>
    /// 逐租户后台执行器（IScope 标记 + 业务接口——约定注册要求）：后台路径
    /// 遍历全部启用租户依次执行委托的通用编排，收编 Hub PostAnalysisService /
    /// Inquiry PointsExpireService 各自手写的逐租户循环。契约三要点：
    /// ① 不新建作用域——实现与调用方共用同一 scoped 作用域（照两处现有
    ///    手写循环的写法），租户上下文经 TenantInfoHolder.Current 传递；
    /// ② 逐个覆盖 scoped 的 TenantInfoHolder.Current——action 执行期间
    ///    holder.Current 指向当前租户；
    /// ③ 执行结束（含异常逸出）恢复 holder.Current 原值——防租户残留泄漏，
    ///    请求作用域内调用不会污染调用方的租户上下文。
    /// </summary>
    public interface ITenantScopedRunner : IScope
    {
        /// <summary>
        /// 逐租户执行委托并返回各租户结果之和：租户取自
        /// IMultiTenantStore&lt;TenantInfo&gt;.GetAllAsync()（store 层已过滤
        /// 禁用/已删除租户，见 MultiTenantStore 的 A3 语义）；每个租户先写入
        /// TenantInfoHolder.Current 再执行 action（同作用域内租户化 DbContext
        /// 过滤器生效）；单个租户异常记 LogError 后继续下一租户（租户间异常
        /// 不传导；OperationCanceledException 原样冒出——与循环头的取消检查
        /// 语义一致，此时不返回累计和，已处理租户的数据已各自落库不丢失；
        /// 注意 TaskCanceledException 派生自 OperationCanceledException，同样
        /// 冒出），返回所有成功租户结果的和；结束后恢复 holder.Current
        /// 原值（无论正常返回还是异常逸出）。
        /// </summary>
        Task<int> RunAllTenantsAsync(Func<CancellationToken, Task<int>> action, CancellationToken cancellationToken = default);
    }
}
