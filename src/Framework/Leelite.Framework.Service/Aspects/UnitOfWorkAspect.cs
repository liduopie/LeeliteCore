using System;
using System.Reflection;
using System.Threading.Tasks;
using AspectInjector.Broker;
using Leelite.Commons.Host;
using Leelite.Framework.Domain.UnitOfWork;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Leelite.Framework.Service.Aspects
{
    /// <summary>
    /// 工作单元拦截器
    /// </summary>
    [Aspect(Scope.Global)]
    public class UnitOfWorkAspect
    {
        private ILoggerFactory _loggerFactory;

        public UnitOfWorkAspect()
        {
            _loggerFactory = HostManager.Context.HostServices.GetService<ILoggerFactory>();
        }

        [Advice(Kind.Around, Targets = Target.Public | Target.Method)]
        public object HandleMethod(
                [Argument(Source.Type)] Type type,
                [Argument(Source.Name)] string name,
                [Argument(Source.Arguments)] object[] arguments,
                [Argument(Source.Metadata)]MethodBase metadata,
                [Argument(Source.Target)] Func<object[], object> method,
                [Argument(Source.Triggers)] Attribute[] triggers)
        {
            var uowAttr = metadata.GetCustomAttribute<UnitOfWorkAttribute>();

            IUnitOfWork unitOfWork = null;
            IServiceScope backgroundScope = null;

            var logger = _loggerFactory.CreateLogger(type.GetGenericTypeName());

            try
            {
                if (uowAttr != null)
                {
                    // Web 请求路径：从请求作用域解析，与仓储构造时 Register 的是同一个 UoW
                    var scopeServices = HostManager.Context.ScopeServicesResolver?.Invoke();

                    if (scopeServices != null)
                    {
                        unitOfWork = (IUnitOfWork)scopeServices.GetService(typeof(IUnitOfWork));
                    }
                    else
                    {
                        // 后台任务路径（无 HttpContext）：每次开独立作用域兜底。
                        // 不能用 HostServices（根容器）直接解析——scoped UoW 会缓存成
                        // 根 scope 单例并跨请求积累遗留 context，事务状态错乱。
                        backgroundScope = HostManager.Context.HostServices.CreateScope();
                        unitOfWork = (IUnitOfWork)backgroundScope.ServiceProvider.GetService(typeof(IUnitOfWork));
                    }

                    // 启动工作单元
                    unitOfWork.Begin();

                    logger.LogInformation($"UnitOfWork Begin {name}");
                }

                var result = method(arguments);

                if (unitOfWork != null)
                {
                    // 织入层拿到的是原始方法的返回值——async 方法为 Task：
                    // 必须等待任务完成再提交事务，否则 SaveChangesAsync 尚在
                    // 执行时 Commit 会撞上"in progress"的连接命令
                    if (result is Task task)
                    {
                        task.GetAwaiter().GetResult();
                    }

                    // 提交工作单元
                    unitOfWork.Commit();

                    logger.LogInformation($"UnitOfWork Commit {name}");
                }

                return result;
            }
            finally
            {
                backgroundScope?.Dispose();
            }
        }
    }
}
