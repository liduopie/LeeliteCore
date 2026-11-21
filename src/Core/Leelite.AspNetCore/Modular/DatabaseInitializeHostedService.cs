using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Commons.Host;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Leelite.AspNetCore.Modular
{
    /// <summary>
    /// 启动期数据库迁移服务：扫描已注册的全部 DbContext 并应用迁移。
    /// 取代各模块各自为政的 UpdateDatabase 逻辑，保证新环境一键初始化。
    /// </summary>
    public class DatabaseInitializeHostedService : IHostedService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<DatabaseInitializeHostedService> _logger;

        public DatabaseInitializeHostedService(
            IServiceProvider serviceProvider,
            ILogger<DatabaseInitializeHostedService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            using var scope = _serviceProvider.CreateScope();
            var provider = scope.ServiceProvider;

            foreach (var contextType in FindDbContextTypes())
            {
                try
                {
                    // 仅处理已通过 AddDbContext 注册的上下文；
                    // GetService 解析（含 options 配置）也可能因依赖缺失失败，
                    // 单个模块失败不阻塞宿主启动，由日志与健康检查暴露
                    if (provider.GetService(contextType) is not DbContext context)
                    {
                        continue;
                    }

                    await context.Database.MigrateAsync(cancellationToken);
                    _logger.LogInformation("数据库迁移完成：{Context}", contextType.Name);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "数据库迁移失败：{Context}", contextType.Name);
                }
            }
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        /// <summary>
        /// 从 DI 注册表收集 DbContext 类型。
        /// 不能用 AppDomain 程序集扫描：物理模块（PluginLoader ALC）里的
        /// DbContext 与默认 ALC 反射到的同名类型不是同一 Type（身份分裂），
        /// GetService(扫描到的 Type) 会落空，导致该上下文的迁移被静默跳过。
        /// 注册表的 ServiceType 与运行时解析身份天然一致。
        /// </summary>
        private static System.Collections.Generic.IEnumerable<Type> FindDbContextTypes()
        {
            return HostManager.Context.ServiceDescriptors
                .Where(d => d.ServiceType != null
                            && typeof(DbContext).IsAssignableFrom(d.ServiceType)
                            && d.ServiceType.IsClass
                            && !d.ServiceType.IsAbstract)
                .Select(d => d.ServiceType)
                .Distinct();
        }
    }
}
