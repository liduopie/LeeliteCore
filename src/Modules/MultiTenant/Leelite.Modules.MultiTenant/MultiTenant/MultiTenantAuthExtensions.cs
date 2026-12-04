using System;
using System.Text;

using Leelite.Modules.MultiTenant.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Microsoft.Extensions.DependencyInjection
{
    /// <summary>
    /// 租户用户 JWT 认证装配：以独立命名方案（TenantBearer）注册 JwtBearer，
    /// 不设全局默认方案——与 Identity 管理端认证（cookie/OpenIddict 及
    /// IdentityServerAdmin 的 "Bearer" 方案）互不影响，
    /// 租户端点以 [Authorize(AuthenticationSchemes = ...)] 显式选用。
    /// 附带 Secret 生产门禁：Production 环境使用不安全密钥直接拒绝启动
    /// （fail-fast），其余环境 LogWarning 留痕（判定规则见
    /// TenantJwtOptions.GetInsecureSecretReasons，门禁先于 JwtBearer 注册执行）。
    /// </summary>
    public static class MultiTenantAuthExtensions
    {
        public static IServiceCollection AddMultiTenantAuth(
            this IServiceCollection services,
            IConfiguration configuration,
            IHostEnvironment environment,
            ILogger logger = null)
        {
            services.Configure<TenantJwtOptions>(configuration.GetSection(TenantJwtOptions.SectionName));
            services.AddScoped<TenantTokenService>();

            // 绑定后的判定对象：配置节缺失时 Get 回落属性默认值（开发密钥）
            var jwt = configuration.GetSection(TenantJwtOptions.SectionName).Get<TenantJwtOptions>()
                      ?? new TenantJwtOptions();

            // 生产门禁（注册 JwtBearer 之前执行）：不安全密钥绝不进入签名配置。
            // 日志经调用方传入（ConfigureServices 阶段宿主容器尚不可 Build，
            // BuildServiceProvider 会触发 ASP0000 且与宿主容器不同源）
            var reasons = TenantJwtOptions.GetInsecureSecretReasons(jwt.Secret);
            if (reasons.Count > 0)
            {
                if (environment.IsProduction())
                {
                    throw new InvalidOperationException(
                        "生产环境检测到不安全的租户 JWT 密钥（配置键 " + TenantJwtOptions.SecretConfigName + "）："
                        + string.Join("；", reasons)
                        + "。请生成强随机密钥覆盖部署配置，例如执行 openssl rand -base64 48，"
                        + "严禁沿用开发占位值（跨宿主须各自独立生成）");
                }

                logger?.LogWarning(
                    "非生产环境使用不安全的租户 JWT 密钥（配置键 {ConfigKey}）：{Reasons}。"
                    + "生产环境将拒绝启动，请以 openssl rand -base64 48 生成的强随机密钥覆盖",
                    TenantJwtOptions.SecretConfigName,
                    string.Join("；", reasons));
            }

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
