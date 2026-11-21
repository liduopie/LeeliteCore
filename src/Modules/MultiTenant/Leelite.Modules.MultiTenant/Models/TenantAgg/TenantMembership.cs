using System;

using Leelite.Framework.Domain.Aggregate;
using Leelite.Framework.Models.Audit;
using Leelite.Framework.Models.SoftDelete;

namespace Leelite.Modules.MultiTenant.Models.TenantAgg
{
    public enum MembershipLevel
    {
        /// <summary>免费版</summary>
        Free,

        /// <summary>基础版</summary>
        Basic,

        /// <summary>专业版</summary>
        Pro,

        /// <summary>企业版</summary>
        Enterprise
    }

    public enum MembershipStatus
    {
        /// <summary>试用中</summary>
        Trial,

        /// <summary>已激活</summary>
        Active,

        /// <summary>已过期</summary>
        Expired,

        /// <summary>已取消</summary>
        Cancelled
    }

    /// <summary>
    /// 租户会员资格（租户级，平台授予）：租户的套餐等级与有效期。
    /// 平台数据模型——不做租户行级过滤（平台管理 API 全量可见），
    /// 租户侧查询通过 QueryParameter.TenantId 显式过滤。
    /// PaymentOrderId 关联支付订单（Payment 域迁入后由外键配置补约束）。
    /// </summary>
    public class TenantMembership : AggregateRoot<long>, ISoftDelete, IAudit<string>
    {
        /// <summary>租户标识（引用 Tenant.Id）</summary>
        public string TenantId { get; set; } = default!;

        public MembershipLevel Level { get; set; } = MembershipLevel.Free;
        public MembershipStatus Status { get; set; } = MembershipStatus.Trial;
        public DateTime StartTime { get; set; }
        public DateTime ExpireTime { get; set; }
        public bool IsTrial { get; set; }

        /// <summary>开通/续费的支付订单（Payment 域迁入后补外键约束）</summary>
        public long? PaymentOrderId { get; set; }

        public bool AutoRenew { get; set; }

        /// <summary>配额定义（JSON）</summary>
        public string? Quotas { get; set; }

        /// <summary>功能开关（JSON）</summary>
        public string? Features { get; set; }

        public DateTime? CancelledTime { get; set; }
        public string? CancelReason { get; set; }
        public string? Remark { get; set; }

        #region IAudit<string>

        public bool IsDeleted { get; set; }
        public string CreatorId { get; set; }
        public string Creator { get; set; }
        public DateTime? CreationTime { get; set; }
        public string LastModifierId { get; set; }
        public string Modifier { get; set; }
        public DateTime? LastModificationTime { get; set; }

        #endregion
    }
}
