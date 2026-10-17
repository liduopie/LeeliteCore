using System;
using System.Linq;
using System.Threading.Tasks;

using Leelite.AspNetCore.Modular;
using Leelite.Commons.Host;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Leelite.Modules.IdentityServer.STS
{
    [Leelite.Core.Module.Dependency.DependsOn(typeof(IdentityServerModule))]
    [Leelite.Core.Module.Dependency.DependsOn(typeof(Leelite.Modules.Identity.UI.IdentityUIModule))]
    public class IdentityServerSTSModule : MvcModuleBase
    {
        public override void ConfigureServices(HostContext context)
        {
            var services = context.ServiceDescriptors;

            // Identity 完整服务（UserManager / SignInManager / cookie 认证 / 外部登录）由 Identity.UI 模块注册

            // 登录/登出路径对齐 Identity.UI 模块的 Razor Pages 区域路由
            services.ConfigureApplicationCookie(options =>
            {
                options.LoginPath = "/Identity/Account/Login";
                options.LogoutPath = "/Identity/Account/Logout";
            });

            services.AddOpenIddict()
                .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<Contexts.OpenIddictDbContext>())
                .AddServer(options =>
                {
                    options.SetAuthorizationEndpointUris("/connect/authorize");
                    options.SetTokenEndpointUris("/connect/token");

                    // SPA（授权码 + PKCE）与程序化访问（客户端凭证）双通道
                    options.AllowAuthorizationCodeFlow().RequireProofKeyForCodeExchange();
                    options.AllowClientCredentialsFlow();

                    options.RegisterScopes(Scopes.OpenId, Scopes.Profile, Scopes.Email, Scopes.Roles);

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
