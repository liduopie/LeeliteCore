using System;

using System.Text.Json.Serialization;

using Leelite.Framework.Service.Dtos;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

namespace Leelite.Modules.MultiTenant.Dtos.TenantMembershipDtos
{
    public class TenantMembershipCreateRequest : IRequest
    {
        public string TenantId { get; set; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public MembershipLevel Level { get; set; } = MembershipLevel.Free;
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public MembershipStatus Status { get; set; } = MembershipStatus.Trial;
        public DateTime StartTime { get; set; }
        public DateTime ExpireTime { get; set; }
        public bool IsTrial { get; set; }
        public bool AutoRenew { get; set; }
        public string? Quotas { get; set; }
        public string? Features { get; set; }
        public string? Remark { get; set; }
    }
}
