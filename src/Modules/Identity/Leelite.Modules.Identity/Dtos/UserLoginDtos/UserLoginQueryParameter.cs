using System;
using System.Linq.Expressions;
using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.Identity.Models.UserLoginAgg;

namespace Leelite.Modules.Identity.Dtos.UserLoginDtos
{
    public class UserLoginQueryParameter : PageParameter<UserLogin>
    {
        /// <summary>用户过滤（0 或未传表示不过滤）</summary>
        public long UserId { get; set; }

        public override Expression<Func<UserLogin, bool>> SatisfiedBy()
        {
            Criterion<UserLogin> c = new TrueCriterion<UserLogin>();

            if (UserId > 0)
                c &= new DirectCriterion<UserLogin>(x => x.UserId == UserId);

            return c.SatisfiedBy();
        }
    }
}

