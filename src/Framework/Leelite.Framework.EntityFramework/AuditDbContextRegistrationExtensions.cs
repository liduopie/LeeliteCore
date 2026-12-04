using Leelite.Framework.EntityFramework.Interceptors;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Microsoft.Extensions.DependencyInjection
{
    /// <summary>
    /// Npgsql DbContext + 审计拦截器的一体化注册：收编 MultiTenantExtensions /
    /// HubModule / InquiryModule 三处逐字重复的 AddDbContext 写法——
    /// ① UseNpgsql(connectionString)；② 审计戳自动填充拦截器（从 DI 解析
    /// AuditSaveChangesInterceptor 单例，注册也在此收编）；③ 与框架 AddDbContext
    /// 惯例一致：迁移期全局压制 PendingModelChangesWarning 模型差异告警。
    /// </summary>
    public static class AuditDbContextRegistrationExtensions
    {
        /// <summary>
        /// 注册 <typeparamref name="TContext"/>：Npgsql provider + 审计拦截器 +
        /// PendingModelChangesWarning 压制三件事一体完成（标准 scoped 注册，
        /// 按请求绑定租户信息，无池化残留问题）。
        /// </summary>
        public static IServiceCollection AddNpgsqlDbContextWithAudit<TContext>(
            this IServiceCollection services,
            string connectionString)
            where TContext : DbContext
        {
            services.AddAuditInterceptor();

            services.AddDbContext<TContext>((serviceProvider, options) =>
            {
                options.UseNpgsql(connectionString);

                // 审计戳自动填充（CreationTime/Creator 等仅空值时填）
                options.AddInterceptors(serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>());

                // 与框架 AddDbContext 惯例一致：迁移期全局压制模型差异告警
                options.ConfigureWarnings(w =>
                    w.Ignore(RelationalEventId.PendingModelChangesWarning));
            });

            return services;
        }
    }
}
