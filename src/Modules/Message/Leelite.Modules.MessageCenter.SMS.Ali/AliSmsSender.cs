using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Aliyun.Acs.Core;
using Aliyun.Acs.Core.Exceptions;
using Aliyun.Acs.Core.Http;
using Aliyun.Acs.Core.Profile;

using Leelite.Modules.MessageCenter.SMS;

using Microsoft.Extensions.Configuration;

namespace Leelite.Modules.MessageCenter.SMS.Ali
{
    /// <summary>
    /// 发送委托：把「发 HTTP 请求」抽象为可替换调用点——生产实现走阿里云 SDK
    /// CommonRequest（照 SMSAliPushProvider.Push 的写法），单测注入假委托
    /// 捕获参数、返回预设响应，绝不发真实请求。SDK 调用为同步，cancellationToken
    /// 在默认实现入口检查一次（SDK 无异步入口，调用中不可中断），透传给未来
    /// 异步实现。
    /// </summary>
    public delegate Task<string> SmsHttpRequestSender(
        SMSAliOptions options,
        IReadOnlyDictionary<string, string> queryParameters,
        CancellationToken cancellationToken);

    /// <summary>
    /// 阿里云短信发送器（ISmsSender 的 AliSMS 实现）：配置入口为
    /// IConfiguration 的 "SMSAli" 配置节（绑定 SMSAliOptions——与
    /// SMSAliPushProvider 的运行时 SetConfig 注入是两条不同的配置链）。
    /// 请求构造与响应判定照 SMSAliPushProvider.Push：CommonRequest（显式
    /// HTTPS——短信内容不应明文传输）+ 响应 JSON 的 Code 字段（OK=受理成功，
    /// 经 SMSAliResponse 共用实现）。异常语义分两类：
    /// 配置缺失抛 InvalidOperationException（该告警）；响应 Code 非 OK、
    /// 非 JSON 与 SDK 层 ClientException/ServerException（网络/签名故障）
    /// 都抛 SmsSendException（通道失败，该降级——调用方可按类型区分，
    /// SDK 异常以 InnerException 保留原始故障）。
    /// </summary>
    public class AliSmsSender : ISmsSender
    {
        /// <summary>阿里云短信 API 固定端点/版本/动作（与推送通道一致）</summary>
        private const string Domain = "dysmsapi.aliyuncs.com";
        private const string Version = "2017-05-25";
        private const string Action = "SendSms";

        /// <summary>SMSAli 配置节名（appsettings 根下）</summary>
        public const string OptionsSectionName = "SMSAli";

        private readonly IConfiguration _configuration;
        private readonly SmsHttpRequestSender _httpSender;

        public AliSmsSender(IConfiguration configuration, SmsHttpRequestSender? httpSender = null)
        {
            _configuration = configuration;
            _httpSender = httpSender ?? SendViaSdk;
        }

        /// <inheritdoc/>
        public async Task SendAsync(string phone, string templateCode, string templateParamJson, CancellationToken cancellationToken = default)
        {
            var options = ResolveOptions();

            // 请求参数组装（键名照 SMSAliPushProvider.Push 的 CommonRequest）
            var queryParameters = new Dictionary<string, string>
            {
                ["PhoneNumbers"] = phone,
                ["SignName"] = options.SignName,
                ["TemplateCode"] = templateCode,
                ["TemplateParam"] = templateParamJson,
            };

            string body;
            try
            {
                body = await _httpSender(options, queryParameters, cancellationToken);
            }
            catch (ServerException ex)
            {
                // SDK 服务端异常（ServerException 派生自 ClientException，须先捕获）：
                // 与「响应未受理」同为通道层失败，统一包成 SmsSendException
                //（Code 未知为 null，原始异常入 Inner），调用方的
                // 「SmsSendException 降级」路径才不会漏掉网络故障
                throw new SmsSendException($"阿里云短信 SDK 调用失败（ServerException）：{ex.Message}", null, ex);
            }
            catch (ClientException ex)
            {
                throw new SmsSendException($"阿里云短信 SDK 调用失败（ClientException）：{ex.Message}", null, ex);
            }

            // SDK CommonRequest 模式对 HTTP 4xx 不抛异常（错误 JSON 原样返回），
            // 业务结果以响应 Code 字段为准（OK=受理成功，经 SMSAliResponse.IsAccepted
            // 共用判定）——未受理抛 SmsSendException（与配置错误区分，
            // 调用方据类型决定告警还是降级）
            if (!SMSAliResponse.IsAccepted(body, out var code))
            {
                throw new SmsSendException(
                    $"阿里云短信发送失败：Code={code ?? "N/A"}, body={body}",
                    code);
            }
        }

        /// <summary>
        /// 解析 SMSAli 配置节：节缺失或任一必需字段为空即抛
        /// InvalidOperationException（消息含节名与缺失字段）。
        /// </summary>
        private SMSAliOptions ResolveOptions()
        {
            var options = _configuration.GetSection(OptionsSectionName).Get<SMSAliOptions>();

            var missing = new List<string>();
            if (options == null)
            {
                missing.AddRange(new[] { nameof(SMSAliOptions.RegionId), nameof(SMSAliOptions.AccessKeyId), nameof(SMSAliOptions.Secret), nameof(SMSAliOptions.SignName) });
            }
            else
            {
                if (string.IsNullOrEmpty(options.RegionId)) missing.Add(nameof(SMSAliOptions.RegionId));
                if (string.IsNullOrEmpty(options.AccessKeyId)) missing.Add(nameof(SMSAliOptions.AccessKeyId));
                if (string.IsNullOrEmpty(options.Secret)) missing.Add(nameof(SMSAliOptions.Secret));
                if (string.IsNullOrEmpty(options.SignName)) missing.Add(nameof(SMSAliOptions.SignName));
            }

            if (missing.Count > 0)
            {
                throw new InvalidOperationException(
                    $"阿里云短信配置缺失：请配置 {OptionsSectionName} 配置节的 {string.Join("、", missing)} 字段。");
            }

            return options!;
        }

        /// <summary>
        /// 生产发送实现：阿里云 SDK CommonRequest（照 SMSAliPushProvider.Push
        /// 的构造与 UTF-8 解码写法；显式 HTTPS——短信内容不应明文传输）。
        /// SDK 调用同步：token 只在入口检查一次，调用进行中不可中断。
        /// </summary>
        private static Task<string> SendViaSdk(
            SMSAliOptions options,
            IReadOnlyDictionary<string, string> queryParameters,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IClientProfile profile = DefaultProfile.GetProfile(options.RegionId, options.AccessKeyId, options.Secret);
            DefaultAcsClient client = new DefaultAcsClient(profile);
            CommonRequest request = new CommonRequest();
            request.Method = MethodType.POST;
            request.Protocol = ProtocolType.HTTPS;
            request.Domain = Domain;
            request.Version = Version;
            request.Action = Action;

            foreach (var (key, value) in queryParameters)
            {
                request.AddQueryParameters(key, value);
            }

            CommonResponse response = client.GetCommonResponse(request);

            return Task.FromResult(Encoding.UTF8.GetString(response.HttpResponse.Content));
        }
    }
}
