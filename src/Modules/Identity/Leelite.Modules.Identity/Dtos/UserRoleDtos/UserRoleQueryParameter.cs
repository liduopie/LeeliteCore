using System;
using System.Linq.Expressions;
using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.Identity.Models.UserRoleAgg;

namespace Leelite.Modules.Identity.Dtos.UserRoleDtos
{
    public class UserRoleQueryParameter : PageParameter<UserRole>
    {
        /// <summary>用户过滤（0 或未传表示不过滤）</summary>
        public long UserId { get; set; }

        public override Expression<Func<UserRole, bool>> SatisfiedBy()
        {
            Criterion<UserRole> c = new TrueCriterion<UserRole>();

            if (UserId > 0)
                // UserId 是私有字段 shadow property（Id 复合键被 Ignore）
                c &= new DirectCriterion<UserRole>(x => Microsoft.EntityFrameworkCore.EF.Property<long>(x, "_userId") == UserId);

            return c.SatisfiedBy();
        }
    }
}

