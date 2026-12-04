using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace Microsoft.Extensions.DependencyInjection
{
    /// <summary>
    /// 纯 C 端 API 宿主的空壳认证装配：收编 Hub.Host / Inquiry.Host 两个
    /// Startup.cs 逐字相同的 cookie 注册。API 宿主无登录页语义——
    /// IdentityConstants.ApplicationScheme（"Identity.Application"，框架
    /// FallbackPolicy 引用的登录 scheme，空壳注册仅使 policy 引用可解析）
    /// 与 "Cookies" 两个 scheme 的登录/拒绝重定向全部压平为 401/403
    /// （无 cookie 可签发 → 匿名/无效身份对受保护端点一律语义化状态码，
    /// 绝不 302 跳 /Account/Login）。本扩展只做认证注册，宿主 Startup 的
    /// 切换已由各宿主调用（Inquiry.Host 于 B8、Hub.Host 于 C9）。
    /// </summary>
    public static class ApiHostAuthenticationExtensions
    {
        /// <summary>
        /// 注册空壳 cookie 认证：两 scheme 的 challenge/forbid 均压平为
        /// 401/403。宿主未挂 Identity 链（无 cookie 签发方），防御性注册
        /// 空 cookie handler 使 FallbackPolicy 引用可解析、不再因缺 handler 500。
        /// </summary>
        public static IServiceCollection AddLeeliteApiHostAuth(this IServiceCollection services)
        {
            services.AddAuthentication()
                .AddCookie(IdentityConstants.ApplicationScheme, options =>
                {
                    FlattenRedirects(options);
                })
                .AddCookie(options =>
                {
                    FlattenRedirects(options);
                });

            return services;
        }

        /// <summary>把登录与拒绝重定向压平为 401/403（API 宿主无 302 语义）</summary>
        private static void FlattenRedirects(CookieAuthenticationOptions options)
        {
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        }
    }
}
