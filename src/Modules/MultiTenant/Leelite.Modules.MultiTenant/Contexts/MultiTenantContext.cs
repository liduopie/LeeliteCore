using System;
using System.Threading;
using System.Threading.Tasks;

using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;

using Leelite.Framework.Domain.Context;
using Leelite.Modules.MultiTenant.Models.TenantAgg;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

using Microsoft.EntityFrameworkCore;

namespace Leelite.Modules.MultiTenant.Contexts
{
    /// <summary>
    /// 多租户域存储：Tenant 注册表（全局，无过滤）+ TenantUser（租户隔离）。
    /// 租户解析由 Finbuckle 管线完成（AddMultiTenantCore/UseMultiTenantCore），
    /// 解析结果由 UseMultiTenantCore 的绑定段写入本 Context 的 TenantInfo；
    /// 数据隔离用框架自有全局过滤器（fail-closed：租户未解析则 0 行），
    /// 写入强制（EnforceTenantOnTracking）对齐 Finbuckle TenantMismatchMode.Throw 语义。
    /// </summary>
    public class MultiTenantContext : EFDbContext
    {
        public MultiTenantContext(DbContextOptions<MultiTenantContext> options) : base(options) { }

        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<TenantUser> TenantUsers => Set<TenantUser>();
        public DbSet<TenantMembership> TenantMemberships => Set<TenantMembership>();

        /// <summary>当前请求解析出的租户信息（Finbuckle 管线按请求绑定）</summary>
        public ITenantInfo? TenantInfo { get; set; }

        /// <summary>当前租户标识（查询过滤器引用；未解析时 null → 过滤器天然无匹配，fail-closed）</summary>
        public string? CurrentTenantId => TenantInfo?.Id;

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.ApplyConfiguration(new Configurations.TenantConfiguration());
            builder.ApplyConfiguration(new Configurations.TenantUserConfiguration());
            builder.ApplyConfiguration(new Configurations.TenantMembershipConfiguration());

            // 租户行级过滤（fail-closed）：租户未解析则 CurrentTenantId 为 null，查询 0 行；
            // Tenant 注册表本身是全局数据，不参与过滤
            builder.Entity<TenantUser>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            EnforceTenantOnTracking();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            EnforceTenantOnTracking();
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        /// <summary>
        /// 写入租户强制：新增实体未设置租户则覆写为当前租户；
        /// 已设置的租户与当前租户不匹配视为越权写入，抛异常；
        /// 无租户上下文时的任何写入都拒绝（fail-closed）。
        /// </summary>
        private void EnforceTenantOnTracking()
        {
            foreach (var entry in ChangeTracker.Entries<TenantUser>())
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        if (TenantInfo == null)
                            throw new InvalidOperationException("未解析到租户上下文，拒绝创建租户数据。");
                        if (string.IsNullOrEmpty(entry.Entity.TenantId))
                            entry.Entity.TenantId = TenantInfo.Id;
                        else if (entry.Entity.TenantId != TenantInfo.Id)
                            throw new InvalidOperationException("实体租户与当前租户不匹配，拒绝写入。");
                        break;
                    case EntityState.Modified:
                    case EntityState.Deleted:
                        if (TenantInfo == null || entry.Entity.TenantId != TenantInfo.Id)
                            throw new InvalidOperationException("实体租户与当前租户不匹配，拒绝变更。");
                        break;
                }
            }
        }
    }
}
