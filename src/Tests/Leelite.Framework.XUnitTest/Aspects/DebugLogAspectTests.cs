#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using Leelite.Commons.Host;
using Leelite.Core.Aspects;
using Leelite.Framework.XUnitTest.TestInfrastructure;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Xunit;

namespace Leelite.Framework.XUnitTest.Aspects
{
    /// <summary>
    /// DebugLogAspect 参数序列化单测：①敏感属性脱敏（名称命中关键词即输出
    /// "***"，嵌套对象与数组/集合同样覆盖，非敏感属性保留）；②Debug 门槛未开时
    /// 延迟求值（不序列化参数——序列化有成本且含敏感字段）；③不可序列化对象
    /// 降级为类型摘要、切面不得影响业务。经 internal 辅助成员测试——切面本体
    /// 由 AspectInjector 织入，单测不触发布 advice。
    /// 归入禁并行 collection：直构用例会临时置空进程级的 HostManager.Context.HostServices
    /// </summary>
    [Collection(TestCollections.HostManagerStaticState)]
    public class DebugLogAspectTests
    {
        /// <summary>形如数据源创建入参的对象：AuthConfig/ApiKey 是生产敏感字段</summary>
        private sealed class DataSourceCreateInput
        {
            public string Name { get; set; } = string.Empty;

            public string AuthConfig { get; set; } = string.Empty;

            public string ApiKey { get; set; } = string.Empty;
        }

        private sealed class NestedSecretHolder
        {
            public string Label { get; set; } = string.Empty;

            public InnerSecret Inner { get; set; } = new InnerSecret();

            public InnerSecret[] Items { get; set; } = Array.Empty<InnerSecret>();

            public List<InnerSecret> List { get; set; } = new List<InnerSecret>();
        }

        private sealed class InnerSecret
        {
            public string Password { get; set; } = string.Empty;

            public string Note { get; set; } = string.Empty;
        }

        /// <summary>序列化时属性 getter 被访问的计数对象：证明延迟求值</summary>
        private sealed class CountingObject
        {
            public int GetterHits { get; private set; }

            public string Value
            {
                get { GetterHits++; return "touch-me"; }
            }
        }

        /// <summary>序列化必炸的对象（自引用）：验证降级为类型摘要</summary>
        private sealed class SelfReferencing
        {
            public SelfReferencing? Child { get; set; }
        }

        /// <summary>评审实例形状：User.Password 是嵌套对象、Tenant.ApiKeyCreatedAt 是可空时间</summary>
        private sealed class UserLikeEntity
        {
            public string UserName { get; set; } = string.Empty;

            public UserPassword Password { get; set; } = new UserPassword();

            public DateTime? ApiKeyCreatedAt { get; set; }
        }

        private sealed class UserPassword
        {
            public string Hash { get; set; } = string.Empty;
        }

        /// <summary>序列化名被 [JsonPropertyName] 改名、CLR 成员名命中敏感词的属性</summary>
        private sealed class RenamedCredential
        {
            public string Label { get; set; } = string.Empty;

            [System.Text.Json.Serialization.JsonPropertyName("credential")]
            public string ApiKey { get; set; } = string.Empty;
        }

        /// <summary>含字典属性的 DTO：字典在属性位置（非顶层）也要摘要</summary>
        private sealed class DictionaryHolderDto
        {
            public string Label { get; set; } = string.Empty;

            public Dictionary<string, string> Values { get; set; } = new Dictionary<string, string>();
        }

        /// <summary>SerializeArgs 用例的字典/JSON 实参形状探针</summary>
        private sealed class OpaqueArgsProbe
        {
            public string Create(Dictionary<string, string> config, JsonNode payload, string name) => name;
        }

        /// <summary>
        /// 属性<strong>声明类型就是泛型字典接口</strong>的 DTO（仓内真实形态：MessageCenter 的
        /// PushPlatformDto.Config / MessageDto.Data 声明为 IDictionary&lt;string,string&gt;，
        /// 键里有 AccessKeyId / Secret 云凭证）——Type.GetInterfaces() 不含类型自身，
        /// 按声明类型解析 converter 时必须把接口本身算作不透明类型
        /// </summary>
        private sealed class InterfaceDeclaredDictionaryDto
        {
            public string Label { get; set; } = string.Empty;

            public IDictionary<string, string>? Config { get; set; }

            public IReadOnlyDictionary<string, string>? Options { get; set; }
        }

        /// <summary>
        /// 原始 JSON 属性与 object 位置的内嵌字典：框架 Menu.CustomData 等声明为
        /// JsonDocument，SafeSerialize 顶层的 IsOpaqueValue 兜底已删除，这些形态
        /// 完全依赖 converter
        /// </summary>
        private sealed class RawJsonHolderDto
        {
            public string Label { get; set; } = string.Empty;

            public JsonElement Element { get; set; }

            public JsonDocument? Document { get; set; }

            public List<object> Bag { get; set; } = new List<object>();
        }

        [Fact]
        public void SafeSerialize_Masks_Sensitive_Top_Level_Properties()
        {
            var input = new DataSourceCreateInput
            {
                Name = "sensor-01",
                AuthConfig = "host=pg;password=SUPERSECRET-AUTHCONFIG",
                ApiKey = "SUPERSECRET-APIKEY",
            };

            var json = DebugLogAspect.SafeSerialize(input);

            // 非敏感属性保留原值
            Assert.Contains("sensor-01", json);
            // 敏感属性替换为占位
            Assert.Contains("***", json);
            Assert.DoesNotContain("SUPERSECRET-AUTHCONFIG", json);
            Assert.DoesNotContain("SUPERSECRET-APIKEY", json);
        }

        [Fact]
        public void SafeSerialize_Masks_Nested_Object_And_Collection_Properties()
        {
            var holder = new NestedSecretHolder
            {
                Label = "keep-label",
                Inner = new InnerSecret { Password = "SUPERSECRET-PWD", Note = "keep-note" },
                Items = new[] { new InnerSecret { Password = "SUPERSECRET-ITEM1", Note = "keep-item" } },
                List = new List<InnerSecret> { new InnerSecret { Password = "SUPERSECRET-LIST1", Note = "keep-list" } },
            };

            var json = DebugLogAspect.SafeSerialize(holder);

            // 非敏感属性在嵌套/数组/集合各层均保留
            Assert.Contains("keep-label", json);
            Assert.Contains("keep-note", json);
            Assert.Contains("keep-item", json);
            Assert.Contains("keep-list", json);
            // 敏感属性在嵌套对象、数组元素、集合元素内全部被替换
            Assert.DoesNotContain("SUPERSECRET-PWD", json);
            Assert.DoesNotContain("SUPERSECRET-ITEM1", json);
            Assert.DoesNotContain("SUPERSECRET-LIST1", json);
            Assert.Contains("\"Password\":\"***\"", json);
        }

        [Theory]
        [InlineData("Password")]
        [InlineData("Pwd")]
        [InlineData("Secret")]
        [InlineData("AuthConfig")]
        [InlineData("ApiKey")]
        [InlineData("Token")]
        [InlineData("PasswordHash")]
        [InlineData("SecurityStamp")]
        [InlineData("AccessKey")]
        [InlineData("PrivateKey")]
        [InlineData("BankAccount")]
        [InlineData("ApplymentData")]
        [InlineData("Authorization")]
        public void Sensitive_Keyword_Is_Hit_Case_Insensitively(string keyword)
        {
            Assert.True(DebugLogAspect.IsSensitive(keyword));
            Assert.True(DebugLogAspect.IsSensitive(keyword.ToLowerInvariant()));
        }

        [Fact]
        public void SerializeArgs_Dictionary_Argument_Is_Summarized_Without_Content()
        {
            // 形参名不敏感的字典实参：逐元素摘要，内容（键与值）不进日志
            MethodInfo method = typeof(OpaqueArgsProbe).GetMethod(nameof(OpaqueArgsProbe.Create))!;
            var dictionary = new Dictionary<string, string> { ["apiKey"] = "SUPERSECRET-IN-ARG-DICT" };

            var json = DebugLogAspect.SerializeArgs(method, new object[] { dictionary, "x", "visible-name" });

            Assert.Contains("visible-name", json);
            Assert.Contains("<Dictionary", json);
            Assert.DoesNotContain("SUPERSECRET-IN-ARG-DICT", json);
            Assert.DoesNotContain("apiKey", json);
        }

        [Fact]
        public void SafeSerialize_Dictionary_Property_In_Dto_Is_Summarized_Without_Content()
        {
            // 字典在 DTO 属性位置（非顶层实参）：converter 统一拦截，内容不透出
            var dto = new DictionaryHolderDto
            {
                Label = "keep-label",
                Values = new Dictionary<string, string> { ["apiKey"] = "SUPERSECRET-IN-PROP-DICT" },
            };

            var json = DebugLogAspect.SafeSerialize(dto);

            Assert.Contains("keep-label", json);
            Assert.Contains("<Dictionary", json);
            Assert.DoesNotContain("SUPERSECRET-IN-PROP-DICT", json);
        }

        [Fact]
        public void SerializeArgs_JsonNode_Argument_Is_Summarized_Without_Content()
        {
            // 原始 JSON 实参绕过属性名脱敏——逐元素摘要，内容不进日志
            MethodInfo method = typeof(OpaqueArgsProbe).GetMethod(nameof(OpaqueArgsProbe.Create))!;
            var node = JsonNode.Parse("{\"apiKey\":\"SUPERSECRET-IN-ARG-NODE\"}");

            var json = DebugLogAspect.SerializeArgs(method, new object?[] { null, node, "visible-name" });

            Assert.Contains("visible-name", json);
            Assert.Contains("<Json", json);
            Assert.DoesNotContain("SUPERSECRET-IN-ARG-NODE", json);
        }

        [Fact]
        public void SerializeArgs_Bearer_Authorization_Parameter_Is_Masked()
        {
            // 裸 Bearer 头形参（authorization 命中关键词）整体替换
            MethodInfo method = typeof(SerializeArgsProbe).GetMethod(nameof(SerializeArgsProbe.SignIn))!;

            var json = DebugLogAspect.SerializeArgs(method, new object[] { "Bearer SUPER-TOKEN", "visible-name" });

            Assert.Contains("visible-name", json);
            Assert.DoesNotContain("SUPER-TOKEN", json);
            Assert.Contains("***", json);
        }

        [Fact]
        public void SafeSerialize_Interface_Declared_Dictionary_Properties_Are_Summarized_Without_Content()
        {
            // 评审发现的真实缺口：属性声明为 IDictionary<,> / IReadOnlyDictionary<,>
            // 接口本身时，按声明类型解析的 converter 曾漏判（GetInterfaces 不含
            // 类型自身）→ 推送平台的云凭证会原样进日志
            var dto = new InterfaceDeclaredDictionaryDto
            {
                Label = "keep-label",
                Config = new Dictionary<string, string> { ["AccessKeyId"] = "SUPERSECRET-IN-IFACE-DICT" },
                Options = new Dictionary<string, string> { ["Secret"] = "SUPERSECRET-IN-RO-IFACE" },
            };

            var json = DebugLogAspect.SafeSerialize(dto);

            Assert.Contains("keep-label", json);
            Assert.DoesNotContain("SUPERSECRET-IN-IFACE-DICT", json);
            Assert.DoesNotContain("SUPERSECRET-IN-RO-IFACE", json);
            // 键本身也可能携带敏感信息，同样不得透出
            Assert.DoesNotContain("AccessKeyId", json);
            Assert.DoesNotContain("Secret", json);
        }

        [Fact]
        public void SafeSerialize_Raw_Json_Types_And_Dictionary_In_Object_Position_Are_Summarized()
        {
            // JsonElement / JsonDocument 属性与 object 位置的内嵌字典：钉住
            // 「按运行时类型分发时仍会再经过 options.Converters」
            var dto = new RawJsonHolderDto
            {
                Label = "keep-label",
                Element = JsonSerializer.Deserialize<JsonElement>("{\"apiKey\":\"SUPERSECRET-IN-ELEMENT\"}"),
                Document = JsonDocument.Parse("{\"apiKey\":\"SUPERSECRET-IN-DOCUMENT\"}"),
                Bag = { "visible-item", new Dictionary<string, string> { ["apiKey"] = "SUPERSECRET-IN-OBJECT-DICT" } },
            };

            var json = DebugLogAspect.SafeSerialize(dto);

            Assert.Contains("keep-label", json);
            Assert.Contains("visible-item", json);
            Assert.DoesNotContain("SUPERSECRET-IN-ELEMENT", json);
            Assert.DoesNotContain("SUPERSECRET-IN-DOCUMENT", json);
            Assert.DoesNotContain("SUPERSECRET-IN-OBJECT-DICT", json);
        }

        [Fact]
        public void Around_And_After_With_Debug_Disabled_Run_Method_Without_Throwing()
        {
            // 直构切面（宿主容器未就绪 → NullLoggerFactory 降级，IsEnabled(Debug)
            // 恒 false）：业务方法照常执行并返回原值、日志/序列化分支短路不炸、
            // 返回值经 After 面也无异常。「不调用序列化」的直证由
            // LogDebug_Does_Not_Serialize_Argument_When_Debug_Disabled 承担
            //（NullLogger 的 IsEnabled 恒 false，同一门槛语义）
            var originalHostServices = HostManager.Context.HostServices;
            HostManager.Context.HostServices = null!;
            try
            {
                var aspect = new DebugLogAspect();
                var selfRef = new SelfReferencing();
                selfRef.Child = selfRef;

                var calls = 0;
                var method = typeof(DebugLogAspect).GetMethod(
                    nameof(DebugLogAspect.Around),
                    BindingFlags.Public | BindingFlags.Instance)!;

                var result = (string)aspect.Around(
                    typeof(object), "Probe", new object[] { selfRef }, method, _ => { calls++; return "ok"; })!;

                Assert.Equal("ok", result);
                Assert.Equal(1, calls);

                aspect.After(typeof(object), selfRef, typeof(string));
            }
            finally
            {
                HostManager.Context.HostServices = originalHostServices!;
            }
        }

        [Fact]
        public void SafeSerialize_Non_String_Sensitive_Property_Is_Skipped_Not_Unserializable()
        {
            // 评审实例形状：Password 是嵌套对象、ApiKeyCreatedAt 是 DateTime?——
            // 占位 "***" 会因类型不符抛异常、整个参数退化 <unserializable>；
            // 正确行为是跳过这两个属性、对象其余字段照常输出
            var entity = new UserLikeEntity
            {
                UserName = "visible-user",
                Password = new UserPassword { Hash = "SUPERSECRET-HASH" },
                ApiKeyCreatedAt = new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc),
            };

            var json = DebugLogAspect.SafeSerialize(entity);

            // 对象仍可序列化（不是类型摘要），非敏感字段保留
            Assert.DoesNotContain("<unserializable", json);
            Assert.Contains("visible-user", json);

            // 敏感字段不出现（嵌套对象的 Hash、时间值都被跳过）
            Assert.DoesNotContain("SUPERSECRET-HASH", json);
            Assert.DoesNotContain("2026-12-03", json);
        }

        [Fact]
        public void SafeSerialize_Dictionary_Returns_Type_Summary_Without_Content()
        {
            // 字典的键可携带敏感信息（属性名脱敏管不到），输出类型摘要、不透内容
            var dictionary = new Dictionary<string, string>
            {
                ["apiKey"] = "SUPERSECRET-IN-DICT",
                ["name"] = "visible",
            };

            var json = DebugLogAspect.SafeSerialize(dictionary);

            // converter 输出 JSON 字符串（带引号），内容不透出
            Assert.Contains("<Dictionary", json);
            Assert.DoesNotContain("SUPERSECRET-IN-DICT", json);
        }

        [Fact]
        public void SafeSerialize_JsonNode_Returns_Type_Summary()
        {
            // 原始 JSON 节点绕过属性名脱敏，一律摘要
            var node = JsonNode.Parse("{\"apiKey\":\"SUPERSECRET-IN-JSON\"}");

            var json = DebugLogAspect.SafeSerialize(node!);

            Assert.Contains("<Json", json);
            Assert.DoesNotContain("SUPERSECRET-IN-JSON", json);
        }

        [Fact]
        public void SafeSerialize_Renamed_JsonPropertyName_Is_Still_Masked_By_Clr_Name()
        {
            // [JsonPropertyName("credential")] 改掉了序列化名——CLR 成员名 ApiKey
            // 仍须命中脱敏
            var payload = new RenamedCredential { Label = "keep-label", ApiKey = "SUPERSECRET-RENAMED" };

            var json = DebugLogAspect.SafeSerialize(payload);

            Assert.Contains("keep-label", json);
            Assert.DoesNotContain("SUPERSECRET-RENAMED", json);
            Assert.DoesNotContain("SUPERSECRET", json);
        }

        [Fact]
        public void SerializeArgs_Masks_Parameter_Matched_By_Parameter_Name()
        {
            // 位置参数（string apiKey 形参）不进对象图属性脱敏——按形参名整体替换
            System.Reflection.MethodInfo method = typeof(SerializeArgsProbe).GetMethod(nameof(SerializeArgsProbe.Create))!;

            var json = DebugLogAspect.SerializeArgs(method, new object[] { "SUPERSECRET-ARG", "visible-name" });

            Assert.Contains("visible-name", json);
            Assert.DoesNotContain("SUPERSECRET-ARG", json);
            Assert.Contains("***", json);
        }

        [Fact]
        public void SerializeArgs_Keeps_Non_Sensitive_Parameters()
        {
            // 脱敏按形参名判定：apiKey 位置的实参无论值是什么都被替换，
            // name 位置的实参保留
            System.Reflection.MethodInfo method = typeof(SerializeArgsProbe).GetMethod(nameof(SerializeArgsProbe.Create))!;

            var json = DebugLogAspect.SerializeArgs(method, new object[] { "plain-value", "visible-name" });

            Assert.Contains("visible-name", json);
            Assert.DoesNotContain("plain-value", json);
            Assert.Contains("***", json);
        }

        /// <summary>SerializeArgs 用例的形参形状探针</summary>
        private sealed class SerializeArgsProbe
        {
            public string Create(string apiKey, string name) => name;

            public string SignIn(string authorization, string name) => name;
        }

        [Fact]
        public void Non_Sensitive_Property_Name_Is_Not_Flagged()
        {
            Assert.False(DebugLogAspect.IsSensitive("Name"));
            Assert.False(DebugLogAspect.IsSensitive("CreationTime"));
        }

        [Fact]
        public void LogDebug_Does_Not_Serialize_Argument_When_Debug_Disabled()
        {
            var counting = new CountingObject();

            // NullLogger 的 IsEnabled 恒 false：消息委托（内含序列化）不得被求值
            DebugLogAspect.LogDebug(
                NullLogger.Instance,
                () => $"Executing args {DebugLogAspect.SafeSerialize(counting)}");

            Assert.Equal(0, counting.GetterHits);
        }

        [Fact]
        public void LogDebug_When_Debug_Disabled_Does_Not_Invoke_Message_Delegate_Even_If_It_Throws()
        {
            // 更强的延迟证明：委托本体抛异常也未被调用（不抛即通过）
            DebugLogAspect.LogDebug(
                NullLogger.Instance,
                () => throw new InvalidOperationException("serialize exploded"));
        }

        [Fact]
        public void LogDebug_Evaluates_And_Writes_When_Debug_Enabled()
        {
            var logger = new RecordingLogger();

            DebugLogAspect.LogDebug(
                logger,
                () => $"Executing args {DebugLogAspect.SafeSerialize(new DataSourceCreateInput { Name = "visible-name" })}");

            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Debug, entry.Level);
            Assert.Null(entry.Exception);
            Assert.Contains("visible-name", entry.Message);
        }

        [Fact]
        public void SafeSerialize_Self_Reference_Falls_Back_To_Type_Summary()
        {
            var node = new SelfReferencing();
            node.Child = node;

            var json = DebugLogAspect.SafeSerialize(node);

            // 既有降级行为：序列化失败给类型摘要，不给空串不给抛
            Assert.StartsWith("<unserializable SelfReferencing", json);
        }

        [Fact]
        public void SafeSerialize_Task_Returns_Task_Summary()
        {
            // 既有行为：async 方法织入后 After 拿到 Task，直接给类型摘要
            Assert.Equal("<task>", DebugLogAspect.SafeSerialize(Task.CompletedTask));
        }
    }
}
