using System;
using System.Threading.Tasks;

using Hangfire.Dashboard;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace Leelite.AspNetCore.Authorization
{
    /// <summary>
    /// Hangfire 面板授权过滤器：对管理面两种登录 cookie scheme
    /// （<see cref="LeeliteAuthorizationDefaults.AdminSchemes"/>）依次认证，
    /// 任一成功即取该 principal——默认 scheme 是 Bearer，
    /// <see cref="HttpContext.User"/> 对 cookie 请求不带身份，不能直接读。
    /// 判定要求已认证，且在 <see cref="RequireAdminRole"/> 为真时
    /// 还要求 <see cref="AdminRole"/> 角色（角色名统一由
    /// <see cref="LeeliteAuthorizationDefaults.ResolveAdminRoleName"/> 解析）。
    /// </summary>
    public class LeeliteDashboardAuthorizationFilter : IDashboardAsyncAuthorizationFilter
    {
        /// <summary>面板是否要求 Admin 角色</summary>
        public bool RequireAdminRole { get; }

        /// <summary>Admin 角色名（经 ResolveAdminRoleName 解析后的实际值）</summary>
        public string AdminRole { get; }

        public LeeliteDashboardAuthorizationFilter(bool requireAdminRole, string adminRole)
        {
            RequireAdminRole = requireAdminRole;
            AdminRole = adminRole;
        }

        /// <summary>
        /// 实现 Hangfire 的异步授权接口（经 <c>DashboardOptions.AsyncAuthorization</c>
        /// 挂载）：判定内部要依次异步认证两个 cookie scheme，走异步接口，不在
        /// 请求线程上同步等待。
        /// </summary>
        public Task<bool> AuthorizeAsync(DashboardContext context)
            => IsAuthorizedAsync(context.GetHttpContext(), RequireAdminRole, AdminRole);

        /// <summary>
        /// 面板判定核心逻辑（公开以便单测）：对 AdminSchemes 里的 scheme 依次
        /// AuthenticateAsync，任一成功即取该 principal；要求已认证，
        /// <paramref name="requireAdminRole"/> 为真时还要求
        /// <paramref name="adminRole"/> 角色。
        /// </summary>
        /// <returns>允许访问面板返回 true，否则 false（Hangfire 将拒绝请求）</returns>
        public static async Task<bool> IsAuthorizedAsync(HttpContext httpContext, bool requireAdminRole, string adminRole)
        {
            foreach (var scheme in LeeliteAuthorizationDefaults.AdminSchemes.Split(','))
            {
                var result = await httpContext.AuthenticateAsync(scheme.Trim());

                if (!result.Succeeded) continue;

                var principal = result.Principal;

                // 要求已认证（成功结果里的 principal 仍可能携带未认证身份）
                if (principal?.Identity?.IsAuthenticated != true) return false;

                return !requireAdminRole || principal.IsInRole(adminRole);
            }

            // 两种 scheme 均认证失败：无论是否要求角色，一律拒绝
            return false;
        }
    }
}
