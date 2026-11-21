using System;
using System.Linq.Expressions;
using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.MessageCenter.Models.PlatformAgg;

namespace Leelite.Modules.MessageCenter.Dtos.PushPlatformDtos
{
    public class PushPlatformQueryParameter : PageParameter<PushPlatform>, IKeyword
    {
        public string Keyword { get; set; }

        public override Expression<Func<PushPlatform, bool>> SatisfiedBy()
        {
            Criterion<PushPlatform> c = new TrueCriterion<PushPlatform>();

            if (!string.IsNullOrEmpty(Keyword))
            {
                // 必须显式 OrCriterion：Criterion 重载了 operator true（恒真），
                // 语言级 a || b 会短路丢弃右侧规约
                var keyword = Keyword.ToLower();

                var nameCriterion = new DirectCriterion<PushPlatform>(x => x.Name.Contains(keyword));
                var providerCriterion = new DirectCriterion<PushPlatform>(x => x.ProviderName.Contains(keyword));

                c &= new OrCriterion<PushPlatform>(nameCriterion, providerCriterion);
            }

            return c.SatisfiedBy();
        }
    }
}

