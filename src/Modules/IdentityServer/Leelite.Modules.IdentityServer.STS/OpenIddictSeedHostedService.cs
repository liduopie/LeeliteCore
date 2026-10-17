using System;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Modules.IdentityServer.Contexts;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using OpenIddict.Abstractions;

namespace Leelite.Modules.IdentityServer.STS
{
    /// <summary>
    /// 启动期播种：从配置节 IdentityServer:Clients 读取客户端定义并注册到 OpenIddict。
    /// Profile 为 IdentityServerSPA 的客户端按 SPA 约定生成重定向地址。
    /// </summary>
    public class OpenIddictSeedHostedService : IHostedService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IConfiguration _configuration;
        private readonly ILogger<OpenIddictSeedHostedService> _logger;

        public OpenIddictSeedHostedService(
            IServiceProvider serviceProvider,
            IConfiguration configuration,
            ILogger<OpenIddictSeedHostedService> logger)
        {
            _serviceProvider = serviceProvider;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            using var scope = _serviceProvider.CreateScope();

            var context = scope.ServiceProvider.GetRequiredService<OpenIddictDbContext>();
            await context.Database.EnsureCreatedAsync(cancellationToken);

            var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

            foreach (var clientId in _configuration.GetSection("IdentityServer:Clients").GetChildren())
            {
                var profile = _configuration[$"IdentityServer:Clients:{clientId.Key}:Profile"];

                var descriptor = new OpenIddictApplicationDescriptor
                {
                    ClientId = clientId.Key,
                    ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
                    Permissions =
                    {
                        OpenIddictConstants.Permissions.Endpoints.Authorization,
                        OpenIddictConstants.Permissions.Endpoints.Token,
                        OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
                        OpenIddictConstants.Permissions.GrantTypes.ClientCredentials,
                        OpenIddictConstants.Permissions.ResponseTypes.Code,
                        OpenIddictConstants.Permissions.Scopes.Email,
                        OpenIddictConstants.Permissions.Scopes.Profile,
                        OpenIddictConstants.Permissions.Scopes.Roles,
                        OpenIddictConstants.Permissions.Prefixes.Scope + "openid",
                    },
                };

                if (string.Equals(profile, "IdentityServerSPA", StringComparison.OrdinalIgnoreCase))
                {
                    // SPA 约定：宿主 5000 端口、Angular 开发服务器 4200 端口
                    descriptor.DisplayName = clientId.Key + " (SPA)";
                    descriptor.RedirectUris.Add(new Uri("http://localhost:4200/authentication/login-callback"));
                    descriptor.PostLogoutRedirectUris.Add(new Uri("http://localhost:4200/authentication/logout-callback"));
                }
                else
                {
                    descriptor.DisplayName = _configuration[$"IdentityServer:Clients:{clientId.Key}:DisplayName"] ?? clientId.Key;
                    var secret = _configuration[$"IdentityServer:Clients:{clientId.Key}:ClientSecret"];
                    if (!string.IsNullOrEmpty(secret))
                    {
                        descriptor.ClientSecret = secret;
                    }
                }

                if (await manager.FindByClientIdAsync(clientId.Key, cancellationToken) is null)
                {
                    await manager.CreateAsync(descriptor, cancellationToken);
                    _logger.LogInformation("OpenIddict 已注册客户端 {ClientId}", clientId.Key);
                }
            }
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
