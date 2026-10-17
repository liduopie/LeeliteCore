using System.Collections.Generic;

using AutoMapper;
using Leelite.Framework.Data.Query.Paging;

namespace Leelite.Framework.Data
{
    public class AutoMapperProfile : Profile
    {
        public AutoMapperProfile()
        {
            // 开放泛型映射需显式转换器：AutoMapper 无法推断 PageList<T> 成员
            // Data 的元素映射，默认映射会抛 "Error creating mapping strategy"
            CreateMap(typeof(PageList<>), typeof(PageList<>))
                .ConvertUsing(typeof(PageListConverter<,>));

            // Use CreateMap... Etc.. here (Profile methods are the same as configuration methods)
        }
    }

    /// <summary>
    /// PageList 元素级映射转换器（分页元数据透传，Data 逐项映射）。
    /// </summary>
    public class PageListConverter<TSource, TDestination> : ITypeConverter<PageList<TSource>, PageList<TDestination>>
    {
        public PageList<TDestination> Convert(PageList<TSource> source, PageList<TDestination> destination, ResolutionContext context)
        {
            if (source == null)
            {
                return null;
            }

            var result = new PageList<TDestination>(
                context.Mapper.Map<IList<TSource>, IList<TDestination>>(source.Data),
                new PageParam { Page = source.Page, PageSize = source.PageSize },
                source.SortItems,
                source.TotalCount)
            {
                // 构造器整除会丢尾页（105/10 得 10 而非 11），此处向上取整修正
                PageCount = source.PageSize > 0 ? (source.TotalCount + source.PageSize - 1) / source.PageSize : 0,
            };

            return result;
        }
    }
}
