using Leelite.Commons.Host;
using Leelite.Core.Module;
using Leelite.Modules.IdentityServer.Contexts;

using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Modules.IdentityServer
{
    public class IdentityServerModule : ModuleBase
    {
        public override void ConfigureServices(HostContext context)
        {
            var services = context.ServiceDescriptors;

            services.AddDbContext<OpenIddictDbContext>("IdentityServer");
            services.AddDbContext<DataProtectionDbContext>("IdentityServer");

            services.AddHealthChecks().AddDbContextCheck<OpenIddictDbContext>(nameof(OpenIddictDbContext), tags: new[] { "database" });
        }
    }
}
