using System;

using Leelite.Commons.Host;
using Leelite.Core.Module.Dependency;
using Leelite.Core.Module;
using Leelite.Framework;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Leelite.Modules.MultiTenant
{
    /// <summary>
    /// 多租户模块：租户实体化（Tenant 聚合/管理 API）+ Finbuckle.MultiTenant 管线装配
    /// （解析策略/租户存储/池化安全）。业务 DbContext 实现 IMultiTenantDbContext、
    /// 实体实现 IMultiTenantEntity 即接入行级隔离。
    /// </summary>
    [DependsOn(typeof(FrameworkModule))]
    public class MultiTenantModule : ModuleBase
    {
        public override void ConfigureServices(HostContext context)
        {
            var services = context.ServiceDescriptors;
            var configuration = context.HostServices.GetService(typeof(IConfiguration)) as IConfiguration
                ?? throw new InvalidOperationException("无法解析 IConfiguration");

            services.AddMultiTenantCore(configuration);

            // 与 IConfiguration 同款宿主早期服务解析（泛型主机默认注册，
            // ConfigureServices 阶段可解析）——Secret 生产门禁的环境判定用
            var environment = context.HostServices.GetService(typeof(IHostEnvironment)) as IHostEnvironment
                ?? throw new InvalidOperationException("无法解析 IHostEnvironment");

            // 门禁警告通道（可空：日志抽象在宿主容器装配早期同样可解析，
            // 解析不到时不阻断——警告留痕尽力而为）
            var logger = context.HostServices.GetService(typeof(ILogger<MultiTenantModule>)) as ILogger<MultiTenantModule>;

            // 租户用户 JWT 认证（命名方案，管理端认证不受影响）；
            // Secret 生产门禁在其内部、注册 JwtBearer 之前执行：
            // Production 不安全密钥 fail-fast，其余环境 LogWarning
            services.AddMultiTenantAuth(configuration, environment, logger);

            services.AddHealthChecks().AddDbContextCheck<Contexts.MultiTenantContext>(tags: new[] { "database" });
        }
    }
}
