using Aliyun.Acs.Core;
using Aliyun.Acs.Core.Exceptions;
using Aliyun.Acs.Core.Http;
using Aliyun.Acs.Core.Profile;

using Leelite.Modules.MessageCenter.Models.PushRecordAgg;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace Leelite.Modules.MessageCenter.SMS.Ali
{
    public class SMSAliPushProvider : PushProviderBase
    {
        private readonly IUserPhoneService _userPhoneService;
        private readonly ILogger<SMSAliPushProvider> _logger;
        private SMSAliOptions _config = new SMSAliOptions();

        public SMSAliPushProvider(IUserPhoneService userPhoneService, ILogger<SMSAliPushProvider> logger)
        {
            _userPhoneService = userPhoneService;
            _logger = logger;
            ProviderName = "AliSMS";
            ConfigSchema = "RegionId、AccessKeyId、Secret、SignName";
        }

        public override bool Push(PushRecord record)
        {
            // 构造请求与发送全程纳入异常捕获：配参段抛穿会导致 Hangfire 页级
            // try 兜底、本页已推送记录的状态不落库。
            try
            {
                IClientProfile profile = DefaultProfile.GetProfile(_config.RegionId, _config.AccessKeyId, _config.Secret);
                DefaultAcsClient client = new DefaultAcsClient(profile);
                CommonRequest request = new CommonRequest();
                request.Method = MethodType.POST;
                request.Domain = "dysmsapi.aliyuncs.com";
                request.Version = "2017-05-25";
                request.Action = "SendSms";
                // request.Protocol = ProtocolType.HTTP;

                request.AddQueryParameters("PhoneNumbers", _userPhoneService.GetPhone(record.UserId));
                request.AddQueryParameters("SignName", _config.SignName);
                request.AddQueryParameters("TemplateCode", record.TemplateCode);
                request.AddQueryParameters("TemplateParam", record.Content);

                CommonResponse response = client.GetCommonResponse(request);

                var body = Encoding.UTF8.GetString(response.HttpResponse.Content);

                WriteLineString(body);

                // SDK CommonRequest 模式对 HTTP 4xx 不抛异常（错误 JSON 原样返回，
                // 实测假密钥 status=404 InvalidAccessKeyId 仍走正常返回），
                // 业务结果以响应 Code 字段为准（OK=受理成功）。
                if (!IsAccepted(body, out var code))
                {
                    MarkFailed(record, "ApiResponse", $"Code={code ?? "N/A"}, body={body}");
                    return false;
                }
            }
            catch (ServerException e)
            {
                MarkFailed(record, "ServerException", e.Message);
                return false;
            }
            catch (ClientException e)
            {
                MarkFailed(record, "ClientException", e.Message);
                return false;
            }
            catch (Exception e)
            {
                MarkFailed(record, "Exception", e.Message);
                return false;
            }

            return true;
        }

        /// <summary>阿里云 SendSms 受理成功判定：响应 JSON 的 Code=OK。</summary>
        private static bool IsAccepted(string body, out string code)
        {
            code = null;

            try
            {
                using var doc = JsonDocument.Parse(body);

                if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("Code", out var prop))
                {
                    code = prop.GetString();
                }

                return string.Equals(code, "OK", StringComparison.OrdinalIgnoreCase);
            }
            catch (JsonException)
            {
                // 非 JSON 响应视为失败
                return false;
            }
        }

        /// <summary>失败语义：记录留痕（State/Remark 随 PushJob.UpdateRange 落库），不再吞异常/错误响应恒 true。</summary>
        private void MarkFailed(PushRecord record, string category, string message)
        {
            record.State = PushState.Failed;
            record.Remark = $"[{category}] {message}";

            WriteLineObject(message);
            _logger.LogError("SMSAli push failed [{Category}] {Message}, record {RecordId}, user {UserId}", category, message, record.Id, record.UserId);
        }

        public override void SetConfig(IDictionary<string, string> config)
        {
            var builder = new ConfigurationBuilder().AddInMemoryCollection(config);

            var configuration = builder.Build();

            configuration.Bind(_config);
        }
    }
}
