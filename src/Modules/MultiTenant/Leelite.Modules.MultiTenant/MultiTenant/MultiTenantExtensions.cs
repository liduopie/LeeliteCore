using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.AspNetCore;
using Finbuckle.MultiTenant.AspNetCore.Extensions;
using Finbuckle.MultiTenant.Extensions;

using Leelite.Modules.MultiTenant.Contexts;
using Leelite.Modules.MultiTenant.MultiTenant;

using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Extensions.DependencyInjection
{
    /// <summary>
    /// Finbuckle.MultiTenant 装配：第三方库仅在 MultiTenant 模块装配层出现，
    /// 业务侧只面对 ITenant 抽象与租户过滤。
    /// </summary>
    public static class MultiTenantExtensions
    {
        /// <summary>
        /// 注册多租户管线与多租户 DbContext（标准 scoped 注册：按请求绑定
        /// TenantInfo，无池化残留问题）。解析顺序：API Key → X-Tenant-Id 头
        /// → JWT/身份声明 → 需要 Route 段解析时在此追加 WithRouteStrategy。
        /// </summary>
        public static IServiceCollection AddMultiTenantCore(this IServiceCollection services, IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("Default");

            services.AddDbContext<MultiTenantContext>(options =>
            {
                options.UseNpgsql(connectionString);

                // 与框架 AddDbContext 惯例一致：迁移期全局压制模型差异告警
                options.ConfigureWarnings(w =>
                    w.Ignore(RelationalEventId.PendingModelChangesWarning));
            });

            services.AddMultiTenant<TenantInfo>()
                .WithStore<MultiTenantStore>(Microsoft.Extensions.DependencyInjection.ServiceLifetime.Scoped)
                .WithStrategy<ApiKeyTenantStrategy>(Microsoft.Extensions.DependencyInjection.ServiceLifetime.Scoped)
                .WithHeaderStrategy("X-Tenant-Id")
                .WithClaimStrategy("tenant_id");

            return services;
        }

        /// <summary>
        /// 多租户解析中间件。放在 UseAuthentication 之后、UseAuthorization 之前，
        /// 保证声明策略可读取已认证用户的 tenant_id 声明。
        /// 解析结果同时绑定到模块内多租户 DbContext 的 TenantInfo（隔离过滤器数据源）。
        /// </summary>
        public static IApplicationBuilder UseMultiTenantCore(this IApplicationBuilder app)
        {
            app.UseMultiTenant();

            app.Use(async (context, next) =>
            {
                var accessor = context.RequestServices.GetService<IMultiTenantContextAccessor>();
                var dbContext = context.RequestServices.GetService<MultiTenantContext>();

                if (accessor != null && dbContext != null)
                {
                    dbContext.TenantInfo = accessor.MultiTenantContext.TenantInfo;
                }

                await next(context);
            });

            return app;
        }
    }
}
