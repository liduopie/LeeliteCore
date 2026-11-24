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

            // 管理面兜底鉴权（两层语义，B2 终审 C-1 收紧；B5 修正 scheme 绑定）：
            // ① FallbackPolicy——未显式标注 [Authorize]/[AllowAnonymous] 的端点
            //    一律要求已认证，且只认管理面 cookie 身份。**登录 cookie 实际
            //    签发在 IdentityConstants.ApplicationScheme（"Identity.Application"，
            //    AddIdentity 注册）**；CookieAuthenticationDefaults（"Cookies"）是
            //    IdentityUIModule 显式 AddCookie 的备用 scheme——两者都必须列入，
            //    否则真实登录 cookie 过不了兜底（B5 演示实测 401 的根因）。
            //    修复 B1 版 "任一 scheme 通过即可"的残留缺口：TenantBearer（C 端
            //    JWT）对无标注管理面端点全量关闭——供应商令牌打管理台账/发放/
            //    冲正等端点一律 401。
            // ② 显式标注即白名单——C 端端点显式 [Authorize(AuthenticationSchemes
            //    = TenantAuthDefaults.SchemeName)] 走自己的 policy，不受本兜底
            //    影响；应当匿名的端点（登录组、健康检查、/admin SPA 回退等）
            //    显式标注 [AllowAnonymous]。
            // ③ 纯 C 端宿主（无 Identity 链）须在宿主侧注册同名 cookie handler
            //    （空注册即可）使 policy 引用可解析——见 Inquiry.Host/Hub.Host
            //    Startup 的 AddCookie("Identity.Application")。
            services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder(
                        "Identity.Application",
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
