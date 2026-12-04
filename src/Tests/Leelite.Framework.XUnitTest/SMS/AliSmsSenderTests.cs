using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Aliyun.Acs.Core.Exceptions;

using Leelite.Modules.MessageCenter.SMS;
using Leelite.Modules.MessageCenter.SMS.Ali;

using Microsoft.Extensions.Configuration;

using Xunit;

// 假委托捕获容器使用可空标注（null! 初始化占位），与项目整体 nullable 上下文解耦
#nullable enable

namespace Leelite.Framework.XUnitTest.SMS
{
    /// <summary>
    /// AliSmsSender 单测：发 HTTP 请求已抽象为可替换委托（SmsHttpRequestSender），
    /// 全部用例注入假委托——绝不发真实请求。覆盖参数组装
    /// （PhoneNumbers/SignName/TemplateCode/TemplateParam，照 SMSAliPushProvider.Push
    /// 的 CommonRequest 键名）、Code=OK 受理判定、非 OK 抛异常（消息带 Code）、
    /// SMSAli 配置缺失抛 InvalidOperationException。
    /// </summary>
    public class AliSmsSenderTests
    {
        /// <summary>假委托捕获容器：记录收到的 query 与 token</summary>
        private sealed class CapturedCall
        {
            public SMSAliOptions Options = null!;
            public IReadOnlyDictionary<string, string> QueryParameters = null!;
            public CancellationToken CancellationToken;
        }

        /// <summary>
        /// 构造配置齐备的 AliSmsSender（假委托捕获请求、返回给定 body）
        /// </summary>
        private static (AliSmsSender Sender, CapturedCall Capture) BuildSender(
            string responseBody,
            IDictionary<string, string?>? configOverride = null,
            CapturedCall? capture = null)
        {
            var settings = new Dictionary<string, string?>
            {
                ["SMSAli:RegionId"] = "cn-hangzhou",
                ["SMSAli:AccessKeyId"] = "test-key",
                ["SMSAli:Secret"] = "test-secret",
                ["SMSAli:SignName"] = "测试签名",
            };

            if (configOverride != null)
            {
                foreach (var (key, value) in configOverride)
                {
                    settings[key] = value;
                }
            }

            var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

            var call = capture ?? new CapturedCall();

            var sender = new AliSmsSender(configuration, (options, query, ct) =>
            {
                call.Options = options;
                call.QueryParameters = query;
                call.CancellationToken = ct;
                return Task.FromResult(responseBody);
            });

            return (sender, call);
        }

        [Fact]
        public async Task SendAsync_Builds_CommonRequest_Parameters()
        {
            var (sender, capture) = BuildSender("{\"Code\":\"OK\"}");

            await sender.SendAsync("13800138000", "SMS_123456", "{\"name\":\"alice\"}");

            Assert.Equal("13800138000", capture.QueryParameters["PhoneNumbers"]);
            Assert.Equal("测试签名", capture.QueryParameters["SignName"]);
            Assert.Equal("SMS_123456", capture.QueryParameters["TemplateCode"]);
            Assert.Equal("{\"name\":\"alice\"}", capture.QueryParameters["TemplateParam"]);
            Assert.Equal("cn-hangzhou", capture.Options.RegionId);
            Assert.Equal("test-key", capture.Options.AccessKeyId);
            Assert.Equal("test-secret", capture.Options.Secret);
        }

        [Fact]
        public async Task SendAsync_Passes_When_Code_OK()
        {
            var (sender, _) = BuildSender("{\"Code\":\"OK\",\"BizId\":\"9006\"}");

            // Code=OK 受理成功——不抛
            await sender.SendAsync("13800138000", "SMS_123456", "{}");
        }

        [Fact]
        public async Task SendAsync_Throws_SmsSendException_With_Code_When_Response_Not_OK()
        {
            var (sender, _) = BuildSender("{\"Code\":\"isv.BUSINESS_LIMIT_CONTROL\",\"Message\":\"触发分钟级流控\"}");

            // 通道未受理：SmsSendException（可区分于配置错误 InvalidOperationException
            // ——调用方据类型决定告警还是降级），消息与 Code 属性都带运营商 Code
            var ex = await Assert.ThrowsAsync<SmsSendException>(
                () => sender.SendAsync("13800138000", "SMS_123456", "{}"));

            Assert.Contains("isv.BUSINESS_LIMIT_CONTROL", ex.Message);
            Assert.Equal("isv.BUSINESS_LIMIT_CONTROL", ex.Code);
        }

        [Fact]
        public async Task SendAsync_Throws_SmsSendException_On_Non_Json_Response()
        {
            var (sender, _) = BuildSender("<html>gateway error</html>");

            var ex = await Assert.ThrowsAsync<SmsSendException>(
                () => sender.SendAsync("13800138000", "SMS_123456", "{}"));

            Assert.Null(ex.Code); // 非 JSON：解析不到 Code
        }

        [Fact]
        public async Task SendAsync_Wraps_Sdk_ClientException_As_SmsSendException()
        {
            // SDK 层网络/签名故障（ClientException）同样包成 SmsSendException
            //（该降级路径不漏掉传输层失败），原始异常保留在 InnerException、Code 为 null
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SMSAli:RegionId"] = "cn-hangzhou",
                ["SMSAli:AccessKeyId"] = "test-key",
                ["SMSAli:Secret"] = "test-secret",
                ["SMSAli:SignName"] = "测试签名",
            }).Build();

            var original = new ClientException("NetworkError", "connection reset");
            var sender = new AliSmsSender(configuration, (_, _, _) => throw original);

            var ex = await Assert.ThrowsAsync<SmsSendException>(
                () => sender.SendAsync("13800138000", "SMS_123456", "{}"));

            Assert.Same(original, ex.InnerException);
            Assert.Null(ex.Code);
        }

        [Fact]
        public async Task SendAsync_Throws_InvalidOperationException_When_Config_Values_Missing()
        {
            // SMSAli 配置节存在但键值为 null——配置入口（appsettings）未填即 fail-fast
            var (sender, _) = BuildSender("{\"Code\":\"OK\"}", configOverride: new Dictionary<string, string?>
            {
                ["SMSAli:RegionId"] = null,
                ["SMSAli:AccessKeyId"] = null,
                ["SMSAli:Secret"] = null,
                ["SMSAli:SignName"] = null,
            });

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => sender.SendAsync("13800138000", "SMS_123456", "{}"));

            Assert.Contains("SMSAli", ex.Message);
        }

        [Fact]
        public async Task SendAsync_Throws_InvalidOperationException_When_Config_Section_Absent()
        {
            // SMSAli 配置节完全缺失（appsettings 无该节）——与键值为 null 的
            // 场景同走 fail-fast，异常含节名
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
            var sender = new AliSmsSender(configuration, (_, _, _) => Task.FromResult("{\"Code\":\"OK\"}"));

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => sender.SendAsync("13800138000", "SMS_123456", "{}"));

            Assert.Contains("SMSAli", ex.Message);
        }

        [Fact]
        public async Task SendViaSdk_Entry_Checks_Cancellation_With_Default_Delegate()
        {
            // 默认委托（SendViaSdk）入口检查取消：已取消的 token 直接抛 OCE，
            // 不构造 SDK client、不发请求
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SMSAli:RegionId"] = "cn-hangzhou",
                ["SMSAli:AccessKeyId"] = "test-key",
                ["SMSAli:Secret"] = "test-secret",
                ["SMSAli:SignName"] = "测试签名",
            }).Build();

            var sender = new AliSmsSender(configuration); // httpSender=null → 默认 SendViaSdk

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => sender.SendAsync("13800138000", "SMS_123456", "{}", cts.Token));
        }

        [Fact]
        public async Task SendAsync_Passes_CancellationToken_To_Http_Delegate()
        {
            using var cts = new CancellationTokenSource();
            var capture = new CapturedCall();
            var (sender, _) = BuildSender("{\"Code\":\"OK\"}", capture: capture);

            await sender.SendAsync("13800138000", "SMS_123456", "{}", cts.Token);

            Assert.True(capture.CancellationToken.CanBeCanceled);
            Assert.Equal(cts.Token, capture.CancellationToken);
        }
    }
}
