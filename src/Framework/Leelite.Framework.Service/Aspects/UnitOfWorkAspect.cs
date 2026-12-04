using System;
using System.Collections.Concurrent;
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
        // 后台路径（无请求作用域）告警去重：按（运行时类型, 方法名）只告警一次，
        // 避免 Hangfire 周期任务每次执行都刷屏。必须用运行时类型（Source.Instance
        // 的实际类型）——声明类型会让 CrudService 基类的标注方法在所有派生服务间
        // 共享一个键、只告警一次且显示基类名
        private static readonly ConcurrentDictionary<(Type Type, string Method), byte> BackgroundWarnings = new ConcurrentDictionary<(Type Type, string Method), byte>();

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
                [Argument(Source.Triggers)] Attribute[] triggers,
                [Argument(Source.Instance)] object instance)
        {
            var uowAttr = metadata.GetCustomAttribute<UnitOfWorkAttribute>();

            IUnitOfWork unitOfWork = null;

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

                        // 启动工作单元
                        unitOfWork.Begin();

                        logger.LogInformation($"UnitOfWork Begin {name}");
                    }
                    else
                    {
                        // 后台任务路径（无 HttpContext）：跳过事务。不再新开作用域解析
                        // UoW——那样的实例没有 Register 任何 context，Begin/Commit 只是
                        // 空转，看似有事务、实际每条 SaveChanges 各自独立提交。后台需要
                        // 事务时请显式用 IUnitOfWork.ExecuteAsync 包裹业务动作（同一作用
                        // 域内先解析仓储再开启事务）
                        var runtimeType = instance?.GetType() ?? type;

                        if (BackgroundWarnings.TryAdd((runtimeType, name), 0))
                        {
                            logger.LogWarning(
                                "[UnitOfWork] {Method} 运行在后台任务路径（无请求作用域），事务已被跳过；" +
                                "后台路径需要事务时请用 IUnitOfWork.ExecuteAsync 显式包裹业务动作" +
                                "（同一作用域内先解析仓储再开启事务）。本方法仅告警一次。",
                                runtimeType.GetGenericTypeName() + "." + name);
                        }
                    }
                }

                var result = method(arguments);

                if (unitOfWork != null)
                {
                    // 织入层拿到的是原始方法的返回值——async 方法为 Task：
                    // 必须等待任务完成再提交事务，否则 SaveChangesAsync 尚在
                    // 执行时 Commit 会撞上"in progress"的连接命令
                    // （同步阻塞等待为已知问题，后续批次处理）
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
            catch
            {
                // method(arguments) 同步抛出、或 task 同步等待抛出都汇聚到这里。
                // Commit 内部失败时已回滚过一次，Rollback 幂等可安全重复调用
                unitOfWork?.Rollback();

                // 保留原始异常栈重抛
                throw;
            }
        }
    }
}
