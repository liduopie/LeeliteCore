using System;
using System.Linq.Expressions;

using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

namespace Leelite.Modules.MultiTenant.Dtos.TenantMembershipDtos
{
    /// <summary>
    /// 会员资格查询（平台数据）：TenantId 显式过滤供租户侧读取自身资格。
    /// </summary>
    public class TenantMembershipQueryParameter : PageParameter<TenantMembership>
    {
        public string? TenantId { get; set; }
        public MembershipLevel? Level { get; set; }
        public MembershipStatus? Status { get; set; }
        public bool? IsTrial { get; set; }
        public bool? Deleted { get; set; } = false;

        public override Expression<Func<TenantMembership, bool>> SatisfiedBy()
        {
            Criterion<TenantMembership> c = new TrueCriterion<TenantMembership>();

            if (!string.IsNullOrEmpty(TenantId))
                c &= new DirectCriterion<TenantMembership>(m => m.TenantId == TenantId);

            if (Level.HasValue)
                c &= new DirectCriterion<TenantMembership>(m => m.Level == Level.Value);

            if (Status.HasValue)
                c &= new DirectCriterion<TenantMembership>(m => m.Status == Status.Value);

            if (IsTrial.HasValue)
                c &= new DirectCriterion<TenantMembership>(m => m.IsTrial == IsTrial.Value);

            if (Deleted.HasValue)
                c &= new DirectCriterion<TenantMembership>(m => m.IsDeleted == Deleted.Value);

            return c.SatisfiedBy();
        }
    }
}
