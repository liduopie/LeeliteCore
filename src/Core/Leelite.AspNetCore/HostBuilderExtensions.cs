using Leelite.AspNetCore.Modular;
using Leelite.Commons.Host;
using Leelite.Core.Mapper;
using Leelite.Core.Modular;
using Leelite.Core.Module;
using Leelite.Core.Plugin;
using Leelite.Framework;

using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Extensions.Hosting
{
    public static class HostBuilderExtensions
    {
        public static IHostBuilder ConfigureLeeliteWebCore(this IHostBuilder builder)
        {
            builder.ConfigureMapper();

            // 模块化加载的配置选项
            builder.ConfigureModuleOptions();
            builder.ConfigureModularOptions();

            // 模块仓库
            builder.ConfigureModuleStore();

            // 模块化管理器
            builder.ConfigureModular();

            builder.ConfigurePlugin();

            builder.ConfigureServices((hostContext, services) =>
            {
                HostManager.Context.HostServices = services.BuildServiceProvider();
            });

            // 启动期对全部已注册 DbContext 应用迁移（新环境一键初始化）。
            // HostedService 按注册顺序执行，必须最先注册才能先于模块的启动服务（播种等）执行；
            // DbContext 类型在 StartAsync 时才扫描，此时模块均已加载。
            builder.ConfigureServices((hostContext, services) =>
            {
                services.AddHostedService<DatabaseInitializeHostedService>();
            });

            // 配置模块
            builder.ConfigureModules();

            builder.ConfigurePlugins();

            return builder;
        }
    }
}
