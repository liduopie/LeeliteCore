using System.Threading;
using System.Threading.Tasks;

namespace Leelite.Modules.MessageCenter.SMS
{
    /// <summary>
    /// 短信发送门面（验证码/通知短信的真实通道）：按运营商模板发送——
    /// 与推送通道（IPushProvider 的 AliSMS）不同链。发送失败抛异常，
    /// 由调用方决定降级策略（如验证码通道回退 Debug 发送器）。
    /// </summary>
    public interface ISmsSender
    {
        /// <summary>
        /// 按模板发送短信：<paramref name="templateParamJson"/> 为模板参数的
        /// JSON 字符串（键值对序列，如 {"code":"123456"}），形参命名与各通道
        /// SDK 对齐（阿里云为 TemplateParam）。
        /// </summary>
        Task SendAsync(string phone, string templateCode, string templateParamJson, CancellationToken cancellationToken = default);
    }
}
