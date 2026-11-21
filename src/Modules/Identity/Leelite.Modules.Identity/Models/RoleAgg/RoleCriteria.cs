using Leelite.Framework.Data.Query.Criteria;

namespace Leelite.Modules.Identity.Models.RoleAgg
{
    public static class RoleCriteria
    {
        public static Criterion<Role> Keyword(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return new TrueCriterion<Role>();

            keyword = keyword.ToLower();

            var nameCriterion = new DirectCriterion<Role>(c => c.Name.Contains(keyword));
            var descriptionCriterion = new DirectCriterion<Role>(c => c.Description.Contains(keyword));

            // 必须显式 OrCriterion：Criterion 重载了 operator true（恒真），
            // 语言级 a || b 会短路丢弃右侧规约（此前 description 条件实际未生效）
            return new OrCriterion<Role>(nameCriterion, descriptionCriterion);
        }
    }
}
