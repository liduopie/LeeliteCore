using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.AspNetCore;
using Finbuckle.MultiTenant.AspNetCore.Extensions;
using Finbuckle.MultiTenant.Extensions;

using Leelite.Modules.MultiTenant.Contexts;
using Leelite.Modules.MultiTenant.MultiTenant;

using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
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
        /// 注册多租户管线。解析顺序：API Key → X-Tenant-Id 头 → JWT/身份声明 →
        /// 需要 Route 段解析时在此追加 WithRouteStrategy。
        /// </summary>
        public static IServiceCollection AddMultiTenantCore(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<MultiTenantContext>(options =>
            {
                var connectionString = configuration.GetConnectionString("Default");
                options.UseNpgsql(connectionString, npgsql =>
                {
                    // 迁移程序集即本模块（与 AddDbContext("Default") 命名约定一致）
                });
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
        /// </summary>
        public static IApplicationBuilder UseMultiTenantCore(this IApplicationBuilder app)
        {
            return app.UseMultiTenant();
        }
    }
}
