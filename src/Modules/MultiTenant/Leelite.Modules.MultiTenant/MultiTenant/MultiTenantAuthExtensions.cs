using System.Text;

using Leelite.Modules.MultiTenant.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Microsoft.Extensions.DependencyInjection
{
    /// <summary>
    /// 租户用户 JWT 认证装配：以命名方案（Bearer）注册 JwtBearer，不设全局
    /// 默认方案——与 Identity 管理端认证（cookie/OpenIddict）互不影响，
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
                .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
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
