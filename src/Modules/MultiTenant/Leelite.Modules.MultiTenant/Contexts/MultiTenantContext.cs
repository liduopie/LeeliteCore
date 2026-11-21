using Leelite.Modules.MultiTenant.Models.TenantAgg;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

using Microsoft.EntityFrameworkCore;

namespace Leelite.Modules.MultiTenant.Contexts
{
    /// <summary>
    /// 多租户域存储：Tenant 注册表（全局，不实现 ITenant 接口故不过滤）+
    /// TenantUser（实现 ITenant&lt;string&gt;，由基类自动接入行级隔离）+
    /// TenantMembership（平台数据，带 TenantId 字段但不实现接口，不做行级过滤）。
    /// 隔离机制（TenantInfo 绑定/查询过滤器/写入强制）全部由
    /// <see cref="MultiTenantDbContext"/> 基类提供。
    /// </summary>
    public class MultiTenantContext : MultiTenantDbContext
    {
        public MultiTenantContext(DbContextOptions<MultiTenantContext> options, MultiTenant.TenantInfoHolder tenantHolder)
            : base(options, tenantHolder)
        {
        }

        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<TenantUser> TenantUsers => Set<TenantUser>();
        public DbSet<TenantMembership> TenantMemberships => Set<TenantMembership>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.ApplyConfiguration(new Configurations.TenantConfiguration());
            builder.ApplyConfiguration(new Configurations.TenantUserConfiguration());
            builder.ApplyConfiguration(new Configurations.TenantMembershipConfiguration());
        }
    }
}
