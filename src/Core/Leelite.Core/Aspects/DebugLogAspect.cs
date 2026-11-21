using System;
using System.Diagnostics;
using System.Text.Json;
using System.Threading.Tasks;

using AspectInjector.Broker;

using Microsoft.Extensions.Logging;

namespace Leelite.Core.Aspects
{
    [Aspect(Scope.Global)]
    public class DebugLogAspect
    {
        private readonly ILoggerFactory _loggerFactory;

        public DebugLogAspect()
        {
            _loggerFactory = LoggerFactory.Create(builder =>
            {
                builder.AddConsole();
            });
        }

        [Advice(Kind.After, Targets = Target.Public | Target.Method)]
        public void After(
            [Argument(Source.Type)] Type type,
            [Argument(Source.ReturnValue)] object value,
            [Argument(Source.ReturnType)] Type valueType)
        {
            var logger = _loggerFactory.CreateLogger(type.GetGenericTypeName());

            logger.LogDebug($"Executing resultType {valueType.Name}");
            logger.LogDebug($"Executing result {SafeSerialize(value)}");
        }

        [Advice(Kind.Around, Targets = Target.Public | Target.Method)]
        public object Around(
            [Argument(Source.Type)] Type type,
            [Argument(Source.Name)] string name,
            [Argument(Source.Arguments)] object[] args,
            [Argument(Source.Target)] Func<object[], object> method)
        {

            var logger = _loggerFactory.CreateLogger(type.GetGenericTypeName());

            logger.LogDebug($"Executing method {name}");

            logger.LogDebug($"Executing args {SafeSerialize(args)}");

            var sw = Stopwatch.StartNew();

            var result = method(args);

            sw.Stop();

            logger.LogDebug($"Executed method {name} in {sw.ElapsedMilliseconds} ms");

            return result;
        }

        /// <summary>
        /// 实体/参数可能含不可 JSON 化的成员（如 Task 的 WaitHandle、循环引用），
        /// 序列化失败降级为类型摘要——日志切面不得影响业务执行
        /// </summary>
        private static string SafeSerialize(object value)
        {
            if (value is Task)
            {
                // async 方法织入后 After 面拿到的是 Task，序列化它会触发
                // WaitHandle 惰性创建，直接给类型摘要
                return "<task>";
            }

            try
            {
                return JsonSerializer.Serialize(value);
            }
            catch (Exception ex)
            {
                return $"<unserializable {value?.GetType().Name ?? "null"}: {ex.GetBaseException().Message}>";
            }
        }
    }
}
