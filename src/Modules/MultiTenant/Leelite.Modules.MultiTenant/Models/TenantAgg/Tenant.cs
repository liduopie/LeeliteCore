using System;

using Leelite.Framework.Domain.Aggregate;
using Leelite.Framework.Models.Audit;
using Leelite.Framework.Models.Enabled;
using Leelite.Framework.Models.SoftDelete;

namespace Leelite.Modules.MultiTenant.Models.TenantAgg
{
    /// <summary>
    /// 租户聚合：一个租户对应一个独立的业务空间（多租户行级隔离的主体）。
    /// 主键采用 string 与 Finbuckle TenantInfo.Id 对齐；业务实体的
    /// IMultiTenantEntity.TenantId 引用此主键。
    /// </summary>
    public class Tenant : AggregateRoot<string>, IEnabled, ISoftDelete, IAudit<string>
    {
        /// <summary>
        /// 租户标识名：唯一索引，供解析策略匹配（API Key 定位/X-Tenant-Id 头/声明）。
        /// 唯一索引区分大小写——应用层应统一小写写入，避免 "ABC"/"abc" 并存
        /// 导致解析命中歧义。
        /// </summary>
        public string Name { get; set; }

        /// <summary>展示标题</summary>
        public string Title { get; set; }

        /// <summary>描述</summary>
        public string? Description { get; set; }

        /// <summary>图标</summary>
        public string? Icon { get; set; }

        #region 微信集成（小程序）

        public string? WxAppId { get; set; }
        public string? WxAppSecret { get; set; }
        public string? WxOriginalId { get; set; }
        public string? DefaultShareImageUrl { get; set; }
        public string? AppBundleId { get; set; }

        #endregion

        #region API Key（外部服务/爬虫认证）

        /// <summary>ApiKey 的 SHA-256 哈希（hex 小写）——明文不落库，
        /// 解析策略对传入 Key 哈希后查此列；Regenerate 只返回一次明文</summary>
        public string? ApiKeyHash { get; set; }
        public DateTime? ApiKeyCreatedAt { get; set; }

        #endregion

        #region 联系人

        public string? ContactName { get; set; }
        public string? ContactPhone { get; set; }

        #endregion

        #region IAudit<string>

        public bool IsDeleted { get; set; }
        public bool IsEnabled { get; set; } = true;
        public string CreatorId { get; set; }
        public string Creator { get; set; }
        public DateTime? CreationTime { get; set; }
        public string LastModifierId { get; set; }
        public string Modifier { get; set; }
        public DateTime? LastModificationTime { get; set; }

        #endregion
    }
}
