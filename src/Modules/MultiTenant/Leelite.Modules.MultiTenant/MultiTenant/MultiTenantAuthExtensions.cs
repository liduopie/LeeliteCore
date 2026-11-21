using System.Text;

using Leelite.Modules.MultiTenant.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Microsoft.Extensions.DependencyInjection
{
    /// <summary>
    /// 租户用户 JWT 认证装配：以独立命名方案（TenantBearer）注册 JwtBearer，
    /// 不设全局默认方案——与 Identity 管理端认证（cookie/OpenIddict 及
    /// IdentityServerAdmin 的 "Bearer" 方案）互不影响，
    /// 租户端点以 [Authorize(AuthenticationSchemes = ...)] 显式选用。
    /// </summary>
    public static class MultiTenantAuthExtensions
    {
        public static IServiceCollection AddMultiTenantAuth(this IServiceCollection services, IConfiguration configuration)
        {
            services.Configure<TenantJwtOptions>(configuration.GetSection(TenantJwtOptions.SectionName));
            services.AddScoped<TenantTokenService>();

            var jwt = configuration.GetSection(TenantJwtOptions.SectionName).Get<TenantJwtOptions>()
                      ?? new TenantJwtOptions();

            services.AddAuthentication()
                .AddJwtBearer(TenantAuthDefaults.SchemeName, options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = jwt.Issuer,
                        ValidateAudience = true,
                        ValidAudience = jwt.Audience,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Secret)),
                        ValidateLifetime = true,
                    };
                });

            return services;
        }
    }
}
