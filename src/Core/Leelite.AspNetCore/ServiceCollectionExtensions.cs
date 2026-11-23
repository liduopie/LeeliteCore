using System;
using Leelite.AspNetCore.Modular;
using Leelite.Core;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class ServiceCollectionExtensions
    {
        public static void AddLeeliteWebCore(this IServiceCollection services, Action<IMvcBuilder> builderAction = null)
        {
            // 数据库迁移服务在 ConfigureLeeliteWebCore（HostBuilder 层）注册，先于所有模块的启动服务

            // IHttpContextAccessor（单例）：UseLeeliteWebCore 挂接的作用域解析器依赖它
            services.AddHttpContextAccessor();

            // 管理面兜底鉴权（两层语义，B2 终审 C-1 收紧）：
            // ① FallbackPolicy——未显式标注 [Authorize]/[AllowAnonymous] 的端点
            //    一律要求已认证，且只认 cookie 身份（Identity.Application，
            //    IdentityUIModule AddCookie 的管理 SPA 登录 cookie）。修复 B1 版
            //    "任一 scheme 通过即可"的残留缺口：TenantBearer（C 端 JWT）对
            //    无标注管理面端点全量关闭——供应商令牌打管理台账/发放/冲正等
            //    端点一律 401。
            // ② 显式标注即白名单——C 端端点显式 [Authorize(AuthenticationSchemes
            //    = TenantAuthDefaults.SchemeName)] 走自己的 policy，不受本兜底
            //    影响；应当匿名的端点（登录组、健康检查、/admin SPA 回退等）
            //    显式标注 [AllowAnonymous]。
            services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder(
                        CookieAuthenticationDefaults.AuthenticationScheme)
                    .RequireAuthenticatedUser()
                    .Build();
            });

            var mvcBuilder = services.AddModularMvc();

            builderAction?.Invoke(mvcBuilder);

            services.AddLeeliteCore();
        }
    }
}
