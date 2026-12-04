#nullable enable
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;

using AspectInjector.Broker;

using Leelite.Commons.Host;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Leelite.Core.Aspects
{
    [Aspect(Scope.Global)]
    public class DebugLogAspect
    {
        /// <summary>
        /// 敏感属性名关键词（不区分大小写的包含匹配）：参数/返回值序列化时命中的
        /// 属性一律脱敏——数据源 AuthConfig（内嵌连接串与密钥）、ApiKey、各类令牌
        /// 与口令不得进日志。PasswordHash/SecurityStamp 由包含匹配连带覆盖；
        /// Authorization 覆盖裸 Bearer 头形参；BankAccount/ApplymentData 对应
        /// 数据库受保护字段（PaymentConfigurations 的 dp: 列）。长期方向：数据库
        /// 受保护字段与脱敏关键词应共用同一来源，避免新增 dp: 列时这里漏配。
        /// </summary>
        internal static readonly string[] SensitiveKeywords =
        {
            "Password", "Pwd", "Secret", "AuthConfig", "ApiKey", "Token",
            "PasswordHash", "SecurityStamp", "AccessKey", "PrivateKey",
            "BankAccount", "ApplymentData", "Authorization",
        };

        private static readonly JsonSerializerOptions SerializerOptions = BuildSerializerOptions();

        private readonly ILoggerFactory _loggerFactory;

        /// <summary>category → logger 缓存：Debug 关闭的热路径只付字典查找，不重复反射拼 category</summary>
        private readonly ConcurrentDictionary<Type, ILogger> _loggers = new ConcurrentDictionary<Type, ILogger>();

        public DebugLogAspect()
        {
            // 统一从宿主容器取日志工厂（同 UnitOfWorkAspect）：日志级别随宿主
            // 配置（appsettings）走。不再自建独立 AddConsole 工厂——它级别硬编码、
            // 每切面实例一个且从不释放，一旦有人调低级别，敏感参数将直落控制台。
            // 切面构造早于宿主装配或单测直构时降级 NullLoggerFactory
            _loggerFactory = HostManager.Context?.HostServices?.GetService<ILoggerFactory>()
                ?? NullLoggerFactory.Instance;
        }

        [Advice(Kind.After, Targets = Target.Public | Target.Method)]
        public void After(
            [Argument(Source.Type)] Type type,
            [Argument(Source.ReturnValue)] object value,
            [Argument(Source.ReturnType)] Type valueType)
        {
            var logger = GetLogger(type);

            // Debug 门槛未开时顶部短路：闭包、参数/返回值序列化都不发生
            if (!logger.IsEnabled(LogLevel.Debug))
                return;

            logger.LogDebug($"Executing resultType {valueType.Name}");
            logger.LogDebug($"Executing result {SafeSerialize(value)}");
        }

        [Advice(Kind.Around, Targets = Target.Public | Target.Method)]
        public object Around(
            [Argument(Source.Type)] Type type,
            [Argument(Source.Name)] string name,
            [Argument(Source.Arguments)] object[] args,
            [Argument(Source.Metadata)] MethodBase metadata,
            [Argument(Source.Target)] Func<object[], object> method)
        {

            var logger = GetLogger(type);

            // Debug 门槛只查一次：关闭时插值字符串、参数序列化、计时都不发生
            //（业务方法照常执行，不能整段 return）
            var debugEnabled = logger.IsEnabled(LogLevel.Debug);

            if (debugEnabled)
            {
                logger.LogDebug($"Executing method {name}");

                // 位置参数（string apiKey 形参等）不进对象图属性脱敏——按形参名
                // 整体判断（不改动原参数数组，业务收到的仍是原值）
                logger.LogDebug($"Executing args {SerializeArgs(metadata, args)}");
            }

            var sw = debugEnabled ? Stopwatch.StartNew() : null;

            var result = method(args);

            sw?.Stop();

            if (debugEnabled)
            {
                logger.LogDebug($"Executed method {name} in {sw!.ElapsedMilliseconds} ms");
            }

            return result;
        }

        /// <summary>category → logger（GetGenericTypeName 只在缓存 miss 时执行）</summary>
        private ILogger GetLogger(Type type)
            => _loggers.GetOrAdd(type, t => _loggerFactory.CreateLogger(t.GetGenericTypeName()));

        /// <summary>
        /// Debug 级别未启用时不求值消息委托（消息内含参数/返回值序列化）——
        /// internal 供单测验证延迟语义
        /// </summary>
        internal static void LogDebug(ILogger logger, Func<string> message)
        {
            if (!logger.IsEnabled(LogLevel.Debug))
                return;

            logger.LogDebug(message());
        }

        /// <summary>属性名命中敏感关键词（不区分大小写包含匹配）即为敏感属性</summary>
        internal static bool IsSensitive(string name)
        {
            foreach (var keyword in SensitiveKeywords)
            {
                if (name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 方法参数序列化：命中敏感词的**形参**对应的实参整体替换为 "***"（位置
        /// 参数不进对象图属性脱敏），其余参数照常序列化（内部仍走对象图脱敏）。
        /// 复制数组脱敏——原数组是业务调用的实参载体，不得改动
        /// </summary>
        internal static string SerializeArgs(MethodBase? method, object?[] args)
        {
            var parameters = method?.GetParameters();

            var masked = new object?[args.Length];
            for (var i = 0; i < args.Length; i++)
            {
                var parameterName = parameters != null && i < parameters.Length
                    ? parameters[i].Name
                    : null;

                var isSensitive = parameterName != null && IsSensitive(parameterName);

                // 双保险：不透明类型（字典/原始 JSON）在逐元素层先摘要（不经
                // 序列化），对象图更深层（属性/集合元素/字典嵌套）由
                // OpaqueTypeJsonConverter 统一拦截
                masked[i] = isSensitive
                    ? "***"
                    : args[i] != null && IsOpaqueValue(args[i])
                        ? $"<{args[i]!.GetType().Name}>"
                        : args[i];
            }

            return SafeSerialize(masked);
        }

        /// <summary>
        /// 构建脱敏序列化配置：反射解析器 + Modifiers 回调改写敏感属性——嵌套
        /// 对象与数组/集合元素的类型同样经过回调，脱敏覆盖整个参数图。
        /// 序列化名（[JsonPropertyName] 可改名）与 CLR 成员名都参与匹配，防改名
        /// 绕过；string 属性占位替代（恒返 "***"，连原始值的内存读取都不发生），
        /// 非 string 属性跳过序列化（占位会因类型不符抛异常、把整个参数退化成
        /// 类型摘要，调试信息全部丢失）。
        /// 字典与原始 JSON 类型（JsonElement/JsonDocument/JsonNode）由
        /// <see cref="OpaqueTypeJsonConverter"/> 统一拦截——键与原始 JSON 绕过
        /// 属性名脱敏，且字典类型的 Properties 为空、modifier 无法表达「整类
        /// 跳过序列化」，converter 是官方扩展点，顶层/嵌套/集合元素全覆盖
        /// </summary>
        private static JsonSerializerOptions BuildSerializerOptions()
        {
            var resolver = new DefaultJsonTypeInfoResolver();

            resolver.Modifiers.Add(typeInfo =>
            {
                foreach (var property in typeInfo.Properties)
                {
                    var clrName = (property.AttributeProvider as MemberInfo)?.Name;

                    if (!IsSensitive(property.Name) && (clrName == null || !IsSensitive(clrName)))
                        continue;

                    if (property.PropertyType == typeof(string))
                    {
                        if (property.Get != null)
                        {
                            property.Get = _ => "***";
                        }
                    }
                    else
                    {
                        property.ShouldSerialize = (_, _) => false;
                    }
                }
            });

            return new JsonSerializerOptions
            {
                TypeInfoResolver = resolver,
                Converters = { new OpaqueTypeJsonConverter() },
                // 日志是人类可读场景：摘要标记 <TypeName> 不做 HTML 转义（非 Web 响应面）
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            };
        }

        /// <summary>
        /// 不透明类型判定——逐元素摘要（<see cref="IsOpaqueValue"/>）与
        /// <see cref="OpaqueTypeJsonConverter"/>（<see cref="IsOpaqueType"/>）共用
        /// 同一份规则，防两处漂移：属性名脱敏管不到的形态一律给类型摘要——
        /// 字典（键可携带敏感信息）、JsonElement/JsonDocument/JsonNode（原始
        /// JSON 绕过属性脱敏），宁可少记，不可泄露
        /// </summary>
        private static bool IsOpaqueValue(object? value)
            => value != null && IsOpaqueType(value.GetType());

        /// <summary>
        /// 类型是否属于不透明形态（规则见 <see cref="IsOpaqueValue"/>）。泛型字典
        /// 接口判定把类型自身一并参与：属性<strong>声明类型</strong>可以就是
        /// IDictionary&lt;,&gt; / IReadOnlyDictionary&lt;,&gt; 接口本身（仓内真实形态：
        /// MessageCenter 的 PushPlatformDto.Config 装着云凭证），而
        /// Type.GetInterfaces() 只返回它继承或实现的接口、不含类型自身
        /// </summary>
        private static bool IsOpaqueType(Type type)
        {
            if (typeof(JsonNode).IsAssignableFrom(type)
                || type == typeof(JsonElement)
                || typeof(JsonDocument).IsAssignableFrom(type)
                || typeof(IDictionary).IsAssignableFrom(type))
            {
                return true;
            }

            if (IsGenericDictionaryInterface(type))
            {
                return true;
            }

            foreach (var iface in type.GetInterfaces())
            {
                if (IsGenericDictionaryInterface(iface))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsGenericDictionaryInterface(Type type)
            => type.IsGenericType
               && (type.GetGenericTypeDefinition() == typeof(IDictionary<,>)
                   || type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>));

        /// <summary>
        /// 实体/参数可能含不可 JSON 化的成员（如 Task 的 WaitHandle、循环引用），
        /// 序列化失败降级为类型摘要——日志切面不得影响业务执行；敏感属性在序列化
        /// 前已被脱敏改写、字典/原始 JSON 由 OpaqueTypeJsonConverter 摘要（见
        /// SerializerOptions）
        /// </summary>
        internal static string SafeSerialize(object? value)
        {
            if (value is Task)
            {
                // async 方法织入后 After 面拿到的是 Task，序列化它会触发
                // WaitHandle 惰性创建，直接给类型摘要
                return "<task>";
            }

            try
            {
                return JsonSerializer.Serialize(value, SerializerOptions);
            }
            catch (Exception ex)
            {
                return $"<unserializable {value?.GetType().Name ?? "null"}: {ex.GetBaseException().Message}>";
            }
        }

        /// <summary>
        /// 字典与原始 JSON 类型的脱敏转换器：无论出现在参数图的哪一层（顶层实参、
        /// 对象属性、集合元素、字典嵌套），一律输出类型摘要——键与原始 JSON 绕过
        /// 属性名脱敏，宁可少记不可泄露；反序列化不支持（日志只写不读）
        /// </summary>
        private sealed class OpaqueTypeJsonConverter : JsonConverterFactory
        {
            public override bool CanConvert(Type typeToConvert) => IsOpaqueType(typeToConvert);

            public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options)
                => (JsonConverter)(Activator.CreateInstance(
                        typeof(OpaqueConverter<>).MakeGenericType(typeToConvert))
                    ?? throw new InvalidOperationException("摘要转换器实例化失败"));

            private sealed class OpaqueConverter<T> : JsonConverter<T>
            {
                public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
                    => throw new NotSupportedException("日志脱敏转换器只写不读");

                public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
                    => writer.WriteStringValue($"<{value?.GetType().Name ?? typeof(T).Name}>");
            }
        }
    }
}
