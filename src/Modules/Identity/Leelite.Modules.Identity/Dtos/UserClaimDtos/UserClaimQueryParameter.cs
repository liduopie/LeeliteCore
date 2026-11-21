using System;
using System.Linq.Expressions;
using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.Identity.Models.UserClaimAgg;

namespace Leelite.Modules.Identity.Dtos.UserClaimDtos
{
    public class UserClaimQueryParameter : PageParameter<UserClaim>
    {
        /// <summary>用户过滤（0 或未传表示不过滤）</summary>
        public long UserId { get; set; }

        public override Expression<Func<UserClaim, bool>> SatisfiedBy()
        {
            Criterion<UserClaim> c = new TrueCriterion<UserClaim>();

            if (UserId > 0)
                c &= new DirectCriterion<UserClaim>(x => x.UserId == UserId);

            return c.SatisfiedBy();
        }
    }
}

