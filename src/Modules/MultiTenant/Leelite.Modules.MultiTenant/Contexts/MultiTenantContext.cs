using Leelite.Modules.MultiTenant.Models.TenantAgg;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

using Microsoft.EntityFrameworkCore;

namespace Leelite.Modules.MultiTenant.Contexts
{
    /// <summary>
    /// 多租户域存储：Tenant 注册表（全局，不实现 ITenant 接口故不过滤）+
    /// TenantUser（实现 ITenant&lt;string&gt;，由基类自动接入行级隔离）。
    /// 隔离机制（TenantInfo 绑定/查询过滤器/写入强制）全部由
    /// <see cref="MultiTenantDbContext"/> 基类提供。
    /// 租户会员/套餐体系（TenantMembership）因业务需求不清晰已移除
    /// （2026-11-22），恢复时按"TenantPlan 定义 + TenantPlanSubscription
    /// 实例快照"同构模型重建。
    /// </summary>
    public class MultiTenantContext : MultiTenantDbContext
    {
        public MultiTenantContext(DbContextOptions<MultiTenantContext> options, MultiTenant.TenantInfoHolder tenantHolder)
            : base(options, tenantHolder)
        {
        }

        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<TenantUser> TenantUsers => Set<TenantUser>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.ApplyConfiguration(new Configurations.TenantConfiguration());
            builder.ApplyConfiguration(new Configurations.TenantUserConfiguration());
        }
    }
}
