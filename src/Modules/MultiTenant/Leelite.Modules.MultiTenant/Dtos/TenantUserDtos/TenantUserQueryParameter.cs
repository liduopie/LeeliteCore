using System;
using System.Linq.Expressions;

using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

namespace Leelite.Modules.MultiTenant.Dtos.TenantUserDtos
{
    public class TenantUserQueryParameter : PageParameter<TenantUser>, IKeyword
    {
        public string Keyword { get; set; }

        public TenantUserType? UserType { get; set; }

        public override Expression<Func<TenantUser, bool>> SatisfiedBy()
        {
            Criterion<TenantUser> c = new TrueCriterion<TenantUser>();

            if (!string.IsNullOrEmpty(Keyword))
            {
                var keyword = Keyword.ToLower();

                var nameCriterion = new DirectCriterion<TenantUser>(x => x.UserName.ToLower().Contains(keyword));
                var nickCriterion = new DirectCriterion<TenantUser>(x => x.NickName != null && x.NickName.ToLower().Contains(keyword));

                c &= new OrCriterion<TenantUser>(nameCriterion, nickCriterion);
            }

            if (UserType.HasValue)
                c &= new DirectCriterion<TenantUser>(x => x.UserType == UserType.Value);

            return c.SatisfiedBy();
        }
    }
}
