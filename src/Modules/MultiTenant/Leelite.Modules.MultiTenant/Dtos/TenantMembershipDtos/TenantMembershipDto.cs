using System;

using System.Text.Json.Serialization;

using Leelite.Framework.Service.Dtos;

namespace Leelite.Modules.MultiTenant.Dtos.TenantMembershipDtos
{
    public class TenantMembershipDto : IDto<long>
    {
        public long Id { get; set; }
        public string TenantId { get; set; }
        public Models.TenantAgg.MembershipLevel Level { get; set; }
        public Models.TenantAgg.MembershipStatus Status { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime ExpireTime { get; set; }
        public bool IsTrial { get; set; }
        public long? PaymentOrderId { get; set; }
        public bool AutoRenew { get; set; }
        public string? Quotas { get; set; }
        public string? Features { get; set; }
        public bool IsDeleted { get; set; }
    }
}
