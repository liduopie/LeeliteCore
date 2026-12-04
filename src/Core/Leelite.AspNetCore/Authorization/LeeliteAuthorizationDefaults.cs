using Microsoft.AspNetCore.Authentication.Cookies;

using Microsoft.Extensions.Configuration;

namespace Leelite.AspNetCore.Authorization
{
    /// <summary>
    /// Leelite 框架授权默认值：管理面 Admin 策略的统一常量定义。
    /// RESTful 控制器默认授权约定与管理面端点（Identity 收口、Inquiry/Hub 修复等）
    /// 一律引用此处常量，避免策略名/角色名散落硬编码。
    /// </summary>
    public static class LeeliteAuthorizationDefaults
    {
        /// <summary>
        /// 管理面 Admin 策略名。
        /// </summary>
        public const string AdminPolicy = "Leelite:Admin";

        // Identity.Application = AddIdentity 注册的登录 cookie（契约常量为
        // IdentityConstants.ApplicationScheme，但它不是编译期常量，本字段被
        // [Authorize(AuthenticationSchemes=...)] attribute 参数消费、必须保持
        // const——故此处保留字面量，与该契约的一致性由
        // LeeliteAuthorizationTests 的 FallbackPolicy/AdminPolicy 断言守护）
        public const string AdminSchemes =
            "Identity.Application," + CookieAuthenticationDefaults.AuthenticationScheme;

        /// <summary>
        /// 管理面角色名（可经配置 Leelite:Authorization:AdminRoleName 覆盖）。
        /// </summary>
        public const string AdminRoleName = "Admin";

        /// <summary>管理面角色名的配置键</summary>
        public const string AdminRoleNameConfigKey = "Leelite:Authorization:AdminRoleName";

        /// <summary>
        /// 解析管理面 Admin 角色名：配置缺失/空/空白一律回落缺省 Admin。
        /// Admin 策略注册（AddLeeliteAuthorization）与 Hangfire 面板过滤器
        /// 共用本方法，回落逻辑只此一份。
        /// </summary>
        /// <param name="configuration">宿主配置；允许为 null（无配置来源时走缺省）</param>
        public static string ResolveAdminRoleName(IConfiguration configuration)
        {
            var configuredRole = configuration?[AdminRoleNameConfigKey];

            return string.IsNullOrWhiteSpace(configuredRole)
                ? AdminRoleName
                : configuredRole;
        }
    }
}
