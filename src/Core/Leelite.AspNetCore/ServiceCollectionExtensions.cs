using System;
using Leelite.AspNetCore.Modular;
using Leelite.Core;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class ServiceCollectionExtensions
    {
        public static void AddLeeliteWebCore(this IServiceCollection services, Action<IMvcBuilder> builderAction = null)
        {
            var mvcBuilder = services.AddModularMvc();

            builderAction?.Invoke(mvcBuilder);

            services.AddLeeliteCore();

            // 启动期对全部已注册 DbContext 应用迁移（新环境一键初始化）
            services.AddHostedService<DatabaseInitializeHostedService>();

            // In production, the Angular files will be served from this directory
            services.AddSpaStaticFiles(configuration =>
            {
                configuration.RootPath = "ClientApp";
            });
        }
    }
}
