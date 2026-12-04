using System;
using System.Linq.Expressions;

using Finbuckle.MultiTenant.Abstractions;

using Leelite.Framework.Domain.Context;
using Leelite.Framework.Models.Tenant;
using Leelite.Modules.MultiTenant.MultiTenant;

using Microsoft.EntityFrameworkCore;

namespace Leelite.Modules.MultiTenant.Contexts
{
    /// <summary>
    /// 租户化 DbContext 基类：应用的业务 Context（如 HubContext）继承此类即接入
    /// 多租户行级隔离，无需重复实现隔离机制。接入方式为约定式——
    /// 实体实现 <see cref="ITenant{string}"/> 即自动获得查询过滤器与写入强制；
    /// 不实现接口的实体保持全局可见（如 Tenant 注册表这类全局数据）。
    /// </summary>
    public abstract class MultiTenantDbContext : EFDbContext
    {
        private readonly TenantInfoHolder _tenantHolder;

        protected MultiTenantDbContext(DbContextOptions options, TenantInfoHolder tenantHolder)
            : base(options)
        {
            _tenantHolder = tenantHolder;
        }

        /// <summary>当前请求解析出的租户信息（UseMultiTenantCore 中间件按请求写入 TenantInfoHolder：匿名/ApiKey/请求头路径沿用 Finbuckle 解析结果，Bearer 路径由中间件按令牌声明查存储后写入并同步 Finbuckle 上下文）</summary>
        public ITenantInfo? TenantInfo => _tenantHolder.Current;

        /// <summary>当前租户标识（查询过滤器引用；未解析时 null → 过滤器天然无匹配，fail-closed）</summary>
        public string? CurrentTenantId => TenantInfo?.Id;

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // 租户行级过滤自动接入（fail-closed）：实现 ITenant<string> 的实体统一挂
            // e.TenantId == CurrentTenantId 过滤器。引用 Context 属性使 EF 按请求
            // 参数化求值；同一实体不可再手工 HasQueryFilter（EF 限制单过滤器）。
            foreach (var entityType in builder.Model.GetEntityTypes())
            {
                if (!typeof(ITenant<string>).IsAssignableFrom(entityType.ClrType))
                    continue;

                var parameter = Expression.Parameter(entityType.ClrType, "e");
                var body = Expression.Equal(
                    Expression.Property(parameter, nameof(ITenant<string>.TenantId)),
                    Expression.Property(Expression.Constant(this), nameof(CurrentTenantId)));
                var lambda = Expression.Lambda(body, parameter);

                builder.Entity(entityType.ClrType).HasQueryFilter(lambda);
            }
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            EnforceTenantOnTracking();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override async System.Threading.Tasks.Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, System.Threading.CancellationToken cancellationToken = default)
        {
            EnforceTenantOnTracking();
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        /// <summary>
        /// 写入租户强制（对实现 ITenant&lt;string&gt; 的实体）：新增实体未设置租户则
        /// 覆写为当前租户；已设置的租户与当前租户不匹配视为越权写入，抛
        /// <see cref="TenantViolationException"/>（异常映射中间件转 403）；
        /// 无租户上下文时的任何写入都拒绝（fail-closed）。
        /// </summary>
        private void EnforceTenantOnTracking()
        {
            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.Entity is not ITenant<string> tenantEntity)
                    continue;

                switch (entry.State)
                {
                    case EntityState.Added:
                        if (TenantInfo == null)
                            throw new TenantViolationException("未解析到租户上下文，拒绝创建租户数据。");
                        if (string.IsNullOrEmpty(tenantEntity.TenantId))
                            tenantEntity.TenantId = TenantInfo.Id;
                        else if (tenantEntity.TenantId != TenantInfo.Id)
                            throw new TenantViolationException("实体租户与当前租户不匹配，拒绝写入。");
                        break;
                    case EntityState.Modified:
                    case EntityState.Deleted:
                        if (TenantInfo == null || tenantEntity.TenantId != TenantInfo.Id)
                            throw new TenantViolationException("实体租户与当前租户不匹配，拒绝变更。");
                        break;
                }
            }
        }
    }
}
