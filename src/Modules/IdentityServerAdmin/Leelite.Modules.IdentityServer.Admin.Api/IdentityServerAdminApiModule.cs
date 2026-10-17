using System.Linq;

using Leelite.Commons.Host;
using Leelite.Core.Module;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Modules.IdentityServer.Admin.Api
{
    public class IdentityServerAdminApiModule : ModuleBase
    {
        public override void ConfigureServices(HostContext context)
        {
            var services = context.ServiceDescriptors;

            var configuration = context.HostServices.GetService<IConfiguration>();

            // 管理员授权策略：角色声明为 Admin 的用户或客户端可访问管理 API
            var administrationRole = configuration["IdentityServer:AdminApiConfiguration:AdministrationRole"] ?? "Admin";

            services.AddAuthorization(options =>
            {
                options.AddPolicy("IdentityServerAdminAdministration",
                    policy => policy.RequireAssertion(ctx => ctx.User.HasClaim(c =>
                        c.Type == "role" && c.Value == administrationRole)));
            });
        }
    }
}
