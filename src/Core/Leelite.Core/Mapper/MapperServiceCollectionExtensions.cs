using Leelite.Commons.Host;

using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Core.Mapper
{
    public static class MapperServiceCollectionExtensions
    {
        public static void AddMapper(this IServiceCollection services)
        {
            var context = HostManager.Context.HostServices.GetService<MapperConfigurationContext>();

            // 门面接口为业务侧依赖；AutoMapper IMapper 保留为内核实现细节
            services.AddSingleton<IObjectMapper>(new AutoMapperObjectMapper(context.CreateMapper()));
        }
    }
}
