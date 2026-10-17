using System;
using System.Linq;
using System.Threading.Tasks;

using Leelite.AspNetCore.Modular;
using Leelite.Commons.Host;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

namespace Leelite.Modules.IdentityServer.STS
{
    public class IdentityServerSTSModule : MvcModuleBase
    {
        public override void ConfigureServices(HostContext context)
        {
            var services = context.ServiceDescriptors;

            services.AddOpenIddict()
                .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<Contexts.OpenIddictDbContext>())
                .AddServer(options =>
                {
                    options.SetAuthorizationEndpointUris("/connect/authorize");
                    options.SetTokenEndpointUris("/connect/token");

                    // SPA（授权码 + PKCE）与程序化访问（客户端凭证）双通道
                    options.AllowAuthorizationCodeFlow().RequireProofKeyForCodeExchange();
                    options.AllowClientCredentialsFlow();

                    options.AddDevelopmentSigningCertificate();
                    options.AddDevelopmentEncryptionCertificate();

                    options.UseAspNetCore()
                        .EnableAuthorizationEndpointPassthrough()
                        .EnableTokenEndpointPassthrough()
                        .DisableTransportSecurityRequirement(); // 开发环境 HTTP，生产部署移除
                })
                .AddValidation(options =>
                {
                    options.UseLocalServer();
                    options.UseAspNetCore();
                });

            // 启动期从 IdentityServer:Clients 配置节播种客户端
            services.AddHostedService<OpenIddictSeedHostedService>();
        }

        public override void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            // OpenIddict 通过认证中间件处理协议端点，无需额外管道
        }
    }
}
