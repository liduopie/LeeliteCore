namespace Leelite.Modules.MultiTenant.Authentication
{
    /// <summary>
    /// 租户 JWT 签发配置（绑定 MultiTenant:Jwt 配置节）。
    /// Secret 默认值仅供开发；生产环境必须通过配置覆盖（≥32 字符）。
    /// </summary>
    public class TenantJwtOptions
    {
        public const string SectionName = "MultiTenant:Jwt";

        /// <summary>签名密钥（对称，HMAC-SHA256，建议 ≥32 字符）</summary>
        public string Secret { get; set; } = "dev-only-tenant-jwt-secret-key-change-me!!";

        /// <summary>签发者</summary>
        public string Issuer { get; set; } = "leelite.multitenant";

        /// <summary>受众</summary>
        public string Audience { get; set; } = "leelite.tenant-api";

        /// <summary>令牌有效期（分钟）</summary>
        public int ExpireMinutes { get; set; } = 120;
    }
}
