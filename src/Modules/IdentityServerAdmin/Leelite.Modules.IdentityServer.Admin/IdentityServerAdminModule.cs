using Leelite.Commons.Host;
using Leelite.Core.Module;
using Leelite.Modules.IdentityServer.Admin.Services;

using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Modules.IdentityServer.Admin
{
    public class IdentityServerAdminModule : ModuleBase
    {
        public override void ConfigureServices(HostContext context)
        {
            var services = context.ServiceDescriptors;

            // OpenIddict 管理：数据访问由 IdentityServer 模块的 OpenIddictDbContext 提供
            services.AddTransient<IOpenIddictApplicationService, OpenIddictApplicationService>();
            services.AddTransient<IOpenIddictScopeService, OpenIddictScopeService>();
        }
    }
}
