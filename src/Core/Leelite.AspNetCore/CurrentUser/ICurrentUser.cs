// 本文件使用可空引用标注（string? UserId 等），与宿主项目整体 nullable 上下文解耦
#nullable enable

namespace Leelite.AspNetCore.CurrentUser
{
    /// <summary>
    /// 业务侧当前用户门面：基于 IHttpContextAccessor 读取当前 HTTP 用户声明。
    /// 用户 Id 解析规则（uid 优先、其次 NameIdentifier；uid 声明存在但为空串
    /// 同样回退到 NameIdentifier）与审计戳拦截器共用同一份 UserClaimResolver，
    /// 禁止复制。无 HttpContext（后台路径）时 IsAuthenticated 为 false、
    /// UserId/UserName 为 null。
    /// </summary>
    public interface ICurrentUser
    {
        /// <summary>当前用户是否已认证（无 HttpContext 时为 false）</summary>
        bool IsAuthenticated { get; }

        /// <summary>用户 Id 原始值：uid 声明优先，其次 NameIdentifier（uid 空串亦回退）；无法解析为 null</summary>
        string? UserId { get; }

        /// <summary>用户名（Name 声明 / Identity.Name）；无法解析为 null</summary>
        string? UserName { get; }

        /// <summary>
        /// 用户 Id 的 long 形态（租户用户主键）：无法解析（未认证、缺声明）或
        /// 非数值时抛 ForbiddenAccessException（403——调用点要求已认证用户）
        /// </summary>
        long UserIdAsLong { get; }

        /// <summary>
        /// 当前用户是否具有指定角色（基于 ClaimTypes.Role 声明）：租户用户
        /// JWT 不签发 role 声明，对 C 端令牌恒为 false——本判定只对管理面
        /// cookie 身份（Identity 链）有意义。
        /// </summary>
        bool IsInRole(string role);
    }
}
