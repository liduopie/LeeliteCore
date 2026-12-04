using System;
using System.Collections.Generic;

namespace Leelite.Modules.MultiTenant.Authentication
{
    /// <summary>
    /// 租户认证方案常量：独立命名（"TenantBearer"）——管理端认证体系
    /// （IdentityServerAdmin 等已注册 "Bearer" 方案）互不冲突。
    /// </summary>
    public static class TenantAuthDefaults
    {
        public const string SchemeName = "TenantBearer";

        /// <summary>
        /// 租户声明类型契约：签发（TenantTokenService）与解析（WithClaimStrategy、
        /// Bearer 路径 FindFirst）两侧必须引用同一常量，任一侧漂移都会让
        /// Bearer 路径静默解析不到租户。声明值填租户 identifier（Tenant.Name）。
        /// </summary>
        public const string TenantClaimType = "tenant_id";
    }

    /// <summary>
    /// 租户 JWT 签发配置（绑定 MultiTenant:Jwt 配置节）。
    /// Secret 默认值仅供开发；生产环境命中不安全判定即拒绝启动
    /// （门禁在 AddMultiTenantAuth，判定规则见 GetInsecureSecretReasons）。
    /// </summary>
    public class TenantJwtOptions
    {
        public const string SectionName = "MultiTenant:Jwt";

        /// <summary>完整配置键（异常/日志消息中指名用）</summary>
        public const string SecretConfigName = SectionName + ":Secret";

        /// <summary>开发默认密钥：仅供开发环境，生产环境命中即拒绝启动</summary>
        public const string DefaultDevSecret = "dev-only-tenant-jwt-secret-key-change-me!!";

        /// <summary>最小密钥长度（字符）——低于此值视为不安全</summary>
        public const int MinSecretLength = 32;

        /// <summary>签名密钥（对称，HMAC-SHA256，建议 ≥32 字符）</summary>
        public string Secret { get; set; } = DefaultDevSecret;

        /// <summary>签发者</summary>
        public string Issuer { get; set; } = "leelite.multitenant";

        /// <summary>受众</summary>
        public string Audience { get; set; } = "leelite.tenant-api";

        /// <summary>令牌有效期（分钟）</summary>
        public int ExpireMinutes { get; set; } = 120;

        /// <summary>
        /// 占位标记（忽略大小写）：仓内开发占位值形如
        /// "inquiry-dev-tenant-jwt-secret-local-only-x7f2!!"（长度足够、不等于
        /// 默认值），只靠默认值/长度两条拦不住，必须按标记命中。标准 base64
        /// 输出不含 '-' 与 '&lt;'，推荐生成方式 openssl rand -base64 48 不会被误伤。
        /// </summary>
        private static readonly string[] InsecureSecretMarkers =
        {
            "<TODO",
            "dev-only",
            "-dev-",
            "local-only",
            "change-me",
        };

        /// <summary>
        /// 判定签名密钥是否不安全（纯函数，供注册门禁与测试共用）：
        /// 等于开发默认密钥 / 长度不足 / 命中占位标记（null/空白同样视为不安全）。
        /// 返回命中的原因列表，空列表表示安全。
        /// </summary>
        public static IReadOnlyList<string> GetInsecureSecretReasons(string secret)
        {
            var reasons = new List<string>();

            if (string.IsNullOrWhiteSpace(secret))
            {
                reasons.Add("密钥未配置或为空白");
                return reasons;
            }

            if (secret == DefaultDevSecret)
            {
                reasons.Add("等于开发默认密钥(DefaultDevSecret)");
            }

            if (secret.Length < MinSecretLength)
            {
                reasons.Add("长度 " + secret.Length + " 小于最小要求 " + MinSecretLength);
            }

            foreach (var marker in InsecureSecretMarkers)
            {
                if (secret.Contains(marker, StringComparison.OrdinalIgnoreCase))
                {
                    reasons.Add("含占位标记 \"" + marker + "\"");
                }
            }

            return reasons;
        }
    }
}
