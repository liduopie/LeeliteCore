using System;
using System.Linq.Expressions;
using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.MessageCenter.Models.TemplateAgg;

namespace Leelite.Modules.MessageCenter.Dtos.TemplateDtos
{
    public class TemplateQueryParameter : PageParameter<Template>, IKeyword
    {
        public string Keyword { get; set; }

        public override Expression<Func<Template, bool>> SatisfiedBy()
        {
            Criterion<Template> c = new TrueCriterion<Template>();

            if (!string.IsNullOrEmpty(Keyword))
            {
                // 必须显式 OrCriterion：Criterion 重载了 operator true（恒真），
                // 语言级 a || b 会短路丢弃右侧规约
                var keyword = Keyword.ToLower();

                var nameCriterion = new DirectCriterion<Template>(x => x.Name.Contains(keyword));
                var codeCriterion = new DirectCriterion<Template>(x => x.TemplateCode.Contains(keyword));
                var typeCodeCriterion = new DirectCriterion<Template>(x => x.MessageTypeCode.Contains(keyword));

                c &= new OrCriterion<Template>(
                    new OrCriterion<Template>(nameCriterion, codeCriterion),
                    typeCodeCriterion);
            }

            return c.SatisfiedBy();
        }
    }
}

