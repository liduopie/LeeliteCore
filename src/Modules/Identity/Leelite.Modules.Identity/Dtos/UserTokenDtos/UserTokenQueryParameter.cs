using System;
using System.Linq.Expressions;
using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.Identity.Models.UserTokenAgg;

namespace Leelite.Modules.Identity.Dtos.UserTokenDtos
{
    public class UserTokenQueryParameter : PageParameter<UserToken>
    {
        /// <summary>用户过滤（0 或未传表示不过滤）</summary>
        public long UserId { get; set; }

        public override Expression<Func<UserToken, bool>> SatisfiedBy()
        {
            Criterion<UserToken> c = new TrueCriterion<UserToken>();

            if (UserId > 0)
                // UserId 是私有字段 shadow property（Id 复合键被 Ignore）
                c &= new DirectCriterion<UserToken>(x => Microsoft.EntityFrameworkCore.EF.Property<long>(x, "_userId") == UserId);

            return c.SatisfiedBy();
        }
    }
}

