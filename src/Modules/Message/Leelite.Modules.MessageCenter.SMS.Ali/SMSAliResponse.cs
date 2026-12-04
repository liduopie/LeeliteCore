using System;
using System.Text.Json;

namespace Leelite.Modules.MessageCenter.SMS.Ali
{
    /// <summary>
    /// 阿里云短信响应解析（共用单一实现）：SDK CommonRequest 模式对 HTTP 4xx
    /// 不抛异常（错误 JSON 原样返回），业务结果以响应 JSON 的 Code 字段为准
    /// （OK=受理成功，大小写不敏感）；非 JSON 响应视为解析失败。
    /// SMSAliPushProvider.Push 与 AliSmsSender 共用本方法，禁止再复制。
    /// </summary>
    public static class SMSAliResponse
    {
        /// <summary>阿里云 SendSms 受理成功的 Code</summary>
        public const string AcceptedCode = "OK";

        /// <summary>
        /// 解析响应 JSON 中的 Code 字段：命中返回 true（code 可能为 null——
        /// JSON 对象无 Code 属性）；响应非 JSON 返回 false（视为失败）。
        /// </summary>
        public static bool TryReadCode(string body, out string? code)
        {
            code = null;

            try
            {
                using var doc = JsonDocument.Parse(body);

                if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("Code", out var prop))
                {
                    code = prop.GetString();
                }

                return true;
            }
            catch (JsonException)
            {
                // 非 JSON 响应视为解析失败
                return false;
            }
        }

        /// <summary>受理判定：Code=OK（大小写不敏感）视为受理成功。</summary>
        public static bool IsAccepted(string body, out string? code)
        {
            return TryReadCode(body, out code)
                   && string.Equals(code, AcceptedCode, StringComparison.OrdinalIgnoreCase);
        }
    }
}
