using System;
using Leelite.AspNetCore.Modular;
using Leelite.Core;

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

            // 管理面兜底鉴权：未显式标注 [Authorize]/[AllowAnonymous] 的端点一律要求已认证，
            // 修复框架管道此前"默认匿名"导致的管理面 API 匿名暴露（B1 审查 C-1）。
            // RequireAuthenticatedUser 不绑定单一 scheme——宿主内 cookie（管理 SPA）
            // 与 TenantBearer（C 端 JWT）任一通过即可；应当匿名的端点
            // （登录组、健康检查、/admin SPA 回退等）须显式标注 [AllowAnonymous]。
            services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build();
            });

            var mvcBuilder = services.AddModularMvc();

            builderAction?.Invoke(mvcBuilder);

            services.AddLeeliteCore();
        }
    }
}
