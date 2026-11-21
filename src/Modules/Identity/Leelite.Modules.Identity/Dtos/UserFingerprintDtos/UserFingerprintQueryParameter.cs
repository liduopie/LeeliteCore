using System;
using System.Linq.Expressions;
using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.Identity.Models.UserFingerprintAgg;

namespace Leelite.Modules.Identity.Dtos.UserFingerprintDtos
{
    public class UserFingerprintQueryParameter : PageParameter<UserFingerprint>
    {
        /// <summary>用户过滤（0 或未传表示不过滤）</summary>
        public long UserId { get; set; }

        public override Expression<Func<UserFingerprint, bool>> SatisfiedBy()
        {
            Criterion<UserFingerprint> c = new TrueCriterion<UserFingerprint>();

            if (UserId > 0)
                c &= new DirectCriterion<UserFingerprint>(x => x.UserId == UserId);

            return c.SatisfiedBy();
        }
    }
}

