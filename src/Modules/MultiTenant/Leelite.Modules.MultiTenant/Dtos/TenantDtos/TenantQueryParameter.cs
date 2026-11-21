using System;
using System.Linq.Expressions;

using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

namespace Leelite.Modules.MultiTenant.Dtos.TenantDtos
{
    public class TenantQueryParameter : PageParameter<Tenant>, IKeyword
    {
        public string Keyword { get; set; }

        public bool? Enabled { get; set; }

        public override Expression<Func<Tenant, bool>> SatisfiedBy()
        {
            Criterion<Tenant> c = new TrueCriterion<Tenant>();

            if (!string.IsNullOrEmpty(Keyword))
                c &= TenantCriteria.Keyword(Keyword);

            if (Enabled.HasValue)
                c &= new DirectCriterion<Tenant>(x => x.IsEnabled == Enabled.Value);

            return c.SatisfiedBy();
        }
    }
}
