using System;

namespace Leelite.Modules.MessageCenter.SMS
{
    /// <summary>
    /// 短信通道发送失败异常（ISmsSender 实现在响应非受理/非 JSON 或 SDK 层
    /// 网络故障时抛出）：与配置错误（InvalidOperationException，该告警）区分
    /// ——本异常表示通道调用已发生但未受理/失败（该降级/重试），调用方可据
    /// 此选择不同处理路径。Message 内含运营商响应的 Code 与原始 body（或 SDK
    /// 故障消息），供留痕与降级判定。
    /// </summary>
    public class SmsSendException : Exception
    {
        /// <summary>运营商响应的 Code（如 isv.BUSINESS_LIMIT_CONTROL）；解析不到（网络故障/非 JSON）为 null</summary>
        public string? Code { get; }

        public SmsSendException(string message, string? code = null) : base(message)
        {
            Code = code;
        }

        public SmsSendException(string message, string? code, Exception innerException) : base(message, innerException)
        {
            Code = code;
        }
    }
}
