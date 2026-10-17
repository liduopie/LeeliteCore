using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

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
                // 仅处理已通过 AddDbContext 注册的上下文
                if (provider.GetService(contextType) is not DbContext context)
                {
                    continue;
                }

                try
                {
                    await context.Database.MigrateAsync(cancellationToken);
                    _logger.LogInformation("数据库迁移完成：{Context}", contextType.Name);
                }
                catch (Exception ex)
                {
                    // 单个模块迁移失败不阻塞宿主启动，由日志与健康检查暴露
                    _logger.LogError(ex, "数据库迁移失败：{Context}", contextType.Name);
                }
            }
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        private static System.Collections.Generic.IEnumerable<Type> FindDbContextTypes()
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.FullName!.StartsWith("Leelite"))
                .SelectMany(a =>
                {
                    try { return a.GetTypes(); }
                    catch (ReflectionTypeLoadException) { return Type.EmptyTypes; }
                })
                .Where(t => typeof(DbContext).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract);
        }
    }
}
