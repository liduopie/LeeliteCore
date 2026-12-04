using System.Linq;
using System.Security.Claims;

// 本文件使用可空引用标注（string? 返回等），与项目整体 nullable 上下文解耦
#nullable enable

namespace Leelite.Framework.Models.Audit
{
    /// <summary>
    /// 当前用户声明解析（静态纯函数）：uid 声明优先、其次 NameIdentifier 的
    /// 解析规则全仓只此一份——AuditSaveChangesInterceptor（审计戳填充）与
    /// Leelite.AspNetCore 的 HttpCurrentUser（业务侧当前用户）共用，禁止复制。
    /// </summary>
    public static class UserClaimResolver
    {
        /// <summary>租户用户 JWT 的用户 Id 声明类型（uid）</summary>
        public const string UserIdClaimType = "uid";

        /// <summary>用户是否已认证（principal/Identity 缺失视为未认证——后台路径安全）</summary>
        public static bool IsAuthenticated(ClaimsPrincipal? user)
            => user?.Identity?.IsAuthenticated == true;

        /// <summary>
        /// 解析用户 Id 原始值：uid（租户用户 JWT）优先，其次 NameIdentifier
        /// （Identity/JWT sub 映射）；uid 声明存在但为空串同样回退到
        /// NameIdentifier；两种声明皆缺返回 null。
        /// </summary>
        public static string? ResolveRawUserId(ClaimsPrincipal user)
        {
            var raw = user.FindFirst(UserIdClaimType)?.Value;

            if (string.IsNullOrEmpty(raw))
                raw = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return raw;
        }

        /// <summary>解析用户名：Name 声明 → Identity.Name → 空串（未认证返回空串）</summary>
        public static string ResolveUserName(ClaimsPrincipal user)
        {
            if (!IsAuthenticated(user))
                return string.Empty;

            return user.FindFirst(ClaimTypes.Name)?.Value
                   ?? user.Identity?.Name
                   ?? string.Empty;
        }
    }
}
