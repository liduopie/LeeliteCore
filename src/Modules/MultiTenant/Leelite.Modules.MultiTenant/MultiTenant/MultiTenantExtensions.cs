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

            // 请求级租户解析结果载体：租户化 DbContext 基类构造注入读取
            services.AddScoped<TenantInfoHolder>();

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
        /// 解析结果无条件写入 TenantInfoHolder（含 null 清空，防请求间残留），
        /// 所有租户化 DbContext 经基类读取，应用新增 Context 无需改此处。
        /// </summary>
        public static IApplicationBuilder UseMultiTenantCore(this IApplicationBuilder app)
        {
            app.UseMultiTenant();

            app.Use(async (context, next) =>
            {
                var accessor = context.RequestServices.GetService<IMultiTenantContextAccessor>();
                var holder = context.RequestServices.GetService<TenantInfoHolder>();

                if (accessor != null && holder != null)
                {
                    holder.Current = accessor.MultiTenantContext?.TenantInfo;
                }

                await next(context);
            });

            return app;
        }
    }
}
