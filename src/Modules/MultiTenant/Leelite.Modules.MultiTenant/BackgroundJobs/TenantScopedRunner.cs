using System;
using System.Threading;
using System.Threading.Tasks;

using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;

using Leelite.Modules.MultiTenant.MultiTenant;

using Microsoft.Extensions.Logging;

namespace Leelite.Modules.MultiTenant.BackgroundJobs
{
    /// <summary>
    /// 逐租户后台执行器默认实现：语义照 Hub PostAnalysisService.ProcessPendingAsync
    /// 与 Inquiry PointsExpireService.ProcessAllTenantsAsync 的现有写法——
    /// ① 不新建作用域：runner 自身就是 scoped 实例，与调用方同 scope，
    ///    租户上下文经 TenantInfoHolder.Current 传递（同 scope 的租户化
    ///    DbContext 过滤器随之生效）；
    /// ② 租户来源唯一：IMultiTenantStore&lt;TenantInfo&gt;.GetAllAsync()——生产
    ///    实现 MultiTenantStore.GetAllAsync 已内建「仅启用且未删除」过滤
    ///    （2026-12 架构评审 A3），runner 不重复实现该过滤（TenantInfo
    ///    本身不携带启用标志，过滤责任在 store 层）；
    /// ③ 单租户异常记 LogError 后继续（OperationCanceledException 除外——
    ///    与循环头的取消检查语义一致，原样冒出），返回各租户结果之和；
    /// ④ 防租户残留泄漏（TenantInfoHolder 注释强调的语义）：入口保存
    ///    holder.Current 原值，无论正常结束还是异常逸出，finally 恢复原值
    ///    ——请求作用域内调用不会把当前请求的租户上下文遗留成最后一个租户。
    /// </summary>
    public class TenantScopedRunner : ITenantScopedRunner
    {
        private readonly IMultiTenantStore<TenantInfo> _tenantStore;
        private readonly TenantInfoHolder _tenantHolder;
        private readonly ILogger<TenantScopedRunner> _logger;

        public TenantScopedRunner(
            IMultiTenantStore<TenantInfo> tenantStore,
            TenantInfoHolder tenantHolder,
            ILogger<TenantScopedRunner> logger)
        {
            _tenantStore = tenantStore;
            _tenantHolder = tenantHolder;
            _logger = logger;
        }

        /// <inheritdoc/>
        public async Task<int> RunAllTenantsAsync(Func<CancellationToken, Task<int>> action, CancellationToken cancellationToken = default)
        {
            var tenants = await _tenantStore.GetAllAsync();

            // 保存调用方的租户上下文原值：跑完（含异常逸出）恢复，防残留泄漏
            var originalTenant = _tenantHolder.Current;

            var total = 0;

            try
            {
                foreach (var tenantInfo in tenants)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        // 租户上下文写入 holder（同 scope 内 DbContext 过滤器生效）
                        _tenantHolder.Current = tenantInfo;

                        total += await action(cancellationToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        // 单租户失败不阻断其余租户；取消（OCE）原样冒出
                        _logger.LogError(ex, "逐租户执行处理租户 {Tenant} 异常", tenantInfo.Identifier);
                    }
                }
            }
            finally
            {
                _tenantHolder.Current = originalTenant;
            }

            return total;
        }
    }
}
