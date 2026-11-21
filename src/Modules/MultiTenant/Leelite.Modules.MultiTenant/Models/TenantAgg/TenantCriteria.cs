using Leelite.Framework.Data.Query.Criteria;

namespace Leelite.Modules.MultiTenant.Models.TenantAgg
{
    public static class TenantCriteria
    {
        /// <summary>
        /// 关键字搜索：Name / Title / Description 任一命中。
        /// 必须显式 OrCriterion——Criterion 重载了 operator true（恒真），
        /// 语言级 a || b 会短路丢弃右侧规约。
        /// </summary>
        public static Criterion<Tenant> Keyword(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return new TrueCriterion<Tenant>();

            keyword = keyword.ToLower();

            var nameCriterion = new DirectCriterion<Tenant>(c => c.Name.ToLower().Contains(keyword));
            var titleCriterion = new DirectCriterion<Tenant>(c => c.Title.ToLower().Contains(keyword));
            var descriptionCriterion = new DirectCriterion<Tenant>(c => c.Description != null && c.Description.ToLower().Contains(keyword));

            return new OrCriterion<Tenant>(
                new OrCriterion<Tenant>(nameCriterion, titleCriterion),
                descriptionCriterion);
        }
    }
}
