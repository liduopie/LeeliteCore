using System;
using System.Linq.Expressions;
using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.Identity.Models.RoleClaimAgg;

namespace Leelite.Modules.Identity.Dtos.RoleClaimDtos
{
    public class RoleClaimQueryParameter : PageParameter<RoleClaim>
    {
        /// <summary>角色过滤（0 或未传表示不过滤）</summary>
        public int RoleId { get; set; }

        public override Expression<Func<RoleClaim, bool>> SatisfiedBy()
        {
            Criterion<RoleClaim> c = new TrueCriterion<RoleClaim>();

            if (RoleId > 0)
                c &= new DirectCriterion<RoleClaim>(x => x.RoleId == RoleId);

            return c.SatisfiedBy();
        }
    }
}

