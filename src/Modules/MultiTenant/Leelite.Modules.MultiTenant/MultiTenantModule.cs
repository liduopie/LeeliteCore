using System;

using Leelite.Commons.Host;
using Leelite.Core.Module.Dependency;
using Leelite.Core.Module;
using Leelite.Framework;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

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

            // 租户用户 JWT 认证（命名方案，管理端认证不受影响）
            services.AddMultiTenantAuth(configuration);

            services.AddHealthChecks().AddDbContextCheck<Contexts.MultiTenantContext>(tags: new[] { "database" });
        }
    }
}
