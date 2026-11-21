using System;
using System.Linq.Expressions;
using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.MessageCenter.Models.MessageTypeAgg;

namespace Leelite.Modules.MessageCenter.Dtos.MessageTypeDtos
{
    public class MessageTypeQueryParameter : PageParameter<MessageType>, IKeyword
    {
        public string Keyword { get; set; }

        public override Expression<Func<MessageType, bool>> SatisfiedBy()
        {
            Criterion<MessageType> c = new TrueCriterion<MessageType>();

            if (!string.IsNullOrEmpty(Keyword))
            {
                // 必须显式 OrCriterion：Criterion 重载了 operator true（恒真），
                // 语言级 a || b 会短路丢弃右侧规约（SQL 里只剩左半边）
                var keyword = Keyword.ToLower();

                var nameCriterion = new DirectCriterion<MessageType>(x => x.Name.Contains(keyword));
                var codeCriterion = new DirectCriterion<MessageType>(x => x.Code.Contains(keyword));

                c &= new OrCriterion<MessageType>(nameCriterion, codeCriterion);
            }

            return c.SatisfiedBy();
        }
    }
}

