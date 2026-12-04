#nullable enable
using System;
using System.IO;
using System.Threading;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Leelite.Framework.EntityFramework.Encryption
{
    /// <summary>
    /// 敏感字段透明加密转换器（基于 ASP.NET Core DataProtection key 管理/轮换）：
    /// 写库 Protect、读库 Unprotect。密文格式 <c>dp:{purpose}:{base64}</c>——
    /// purpose 内嵌使读侧可重建隔离 protector。兼容语义：无前缀的值视为历史
    /// 明文原样返回（存量数据平滑过渡）；provider 不可用时（设计期建模/迁移）
    /// 退化为恒等转换。宿主启动时调用 <see cref="InitStandalone"/> 接入专用
    /// 数据保护 provider（固定应用名，与宿主级 DataProtection 隔离——认证
    /// cookie 不跨宿主互通，dp: 密文仍跨宿主互解）。
    /// 解密失败不再静默：经 <see cref="UnprotectFailed"/> 回调留痕（AddAuditInterceptor
    /// 订阅记 LogError），返回值保持原密文原样返回的降级语义。
    /// 注意：加密后字段不可做数据库侧等值/模糊查询，仅适合整存整取的敏感值。
    /// </summary>
    public static class ProtectedStringConverter
    {
        private const string Prefix = "dp:";
        private const string MasterPurpose = "Leelite.ProtectedString";

        /// <summary>
        /// 专用 provider 的固定应用名：所有宿主一致才能互相解密 dp: 密文
        ///（Hub.Host 写、HubAdmin.Host 读）；宿主级 DataProtection 保持默认
        /// 判别名（各宿主互不互通），认证 cookie 不因此跨宿主
        /// </summary>
        public const string StandaloneApplicationName = "Leelite.ProtectedString";

        private static IDataProtectionProvider? _provider;

        private static Action<string, Exception>? _unprotectFailed;

        /// <summary>
        /// 解密失败回调（Unprotect 内 protector.Unprotect 抛出时触发，返回原密文前
        /// 调用）：第一参数是脱敏的密文描述（purpose + 密文长度，不含密文全文），
        /// 第二参数是原始异常。AddAuditInterceptor 经
        /// <see cref="TrySubscribeUnprotectFailed"/> 幂等订阅记 LogError；宿主可
        /// 自行替换
        /// </summary>
        public static Action<string, Exception>? UnprotectFailed
        {
            get => _unprotectFailed;
            set => _unprotectFailed = value;
        }

        /// <summary>
        /// 仅当回调尚未被订阅时登记（原子操作，返回是否登记成功）：AddAuditInterceptor
        /// 的单例工厂用它幂等订阅——多个容器各自解析拦截器时后到者不覆盖先到者，
        /// 避免全局回调被指向已释放的容器
        /// </summary>
        public static bool TrySubscribeUnprotectFailed(Action<string, Exception> handler)
            => Interlocked.CompareExchange(ref _unprotectFailed, handler, null) == null;

        /// <summary>测试/宿主替换 provider 的直通入口（显式 provider 形态）</summary>
        public static void Init(IDataProtectionProvider provider)
        {
            _provider = provider;
        }

        /// <summary>
        /// 宿主启动时创建并接入专用数据保护 provider（UseLeeliteWebCore 内调用）：
        /// 固定应用名 <see cref="StandaloneApplicationName"/>；密钥目录由宿主配置
        /// 决定——配置后与宿主级 DataProtection 共享同一密钥目录（密钥环共享、
        /// 应用名不同 → purpose 链不同，认证 cookie 仍不可跨宿主解密），未配置
        /// 则走默认密钥位置（有用户 profile 时 ~/.aspnet/DataProtection-Keys，
        /// 无 HOME 的容器退化为进程内 ephemeral）
        /// </summary>
        public static void InitStandalone(string? keyDirectory)
        {
            _provider = string.IsNullOrEmpty(keyDirectory)
                ? DataProtectionProvider.Create(StandaloneApplicationName)
                : DataProtectionProvider.Create(
                    new DirectoryInfo(keyDirectory),
                    builder => builder.SetApplicationName(StandaloneApplicationName));
        }

        /// <summary>为指定 purpose 生成挂载到实体属性的值转换器</summary>
        public static ValueConverter<string, string> For(string purpose)
        {
            return new ValueConverter<string, string>(
                v => Protect(v, purpose),
                v => Unprotect(v),
                new ConverterMappingHints(size: 512));
        }

        private static string Protect(string value, string purpose)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            var protector = GetProtector(purpose);
            if (protector == null)
                return value;

            return $"{Prefix}{purpose}:{protector.Protect(value)}";
        }

        private static string Unprotect(string value)
        {
            if (string.IsNullOrEmpty(value) || !value.StartsWith(Prefix, StringComparison.Ordinal))
                return value;

            // 格式：dp:{purpose}:{payload}
            var body = value.Substring(Prefix.Length);
            var separator = body.IndexOf(':');
            if (separator <= 0)
                return value; // 格式异常，原样返回不炸读取

            var purpose = body.Substring(0, separator);
            var payload = body.Substring(separator + 1);

            var protector = GetProtector(purpose);
            if (protector == null)
                return value;

            try
            {
                return protector.Unprotect(payload);
            }
            catch (Exception ex)
            {
                // 密钥轮换丢失等场景：返回原密文（上层可见异常标记）优于读崩溃；
                // 同时经回调留痕（解密失败不再静默），描述只带 purpose 与长度。
                // 回调调用包在自身 try/catch 内——日志 provider 抛异常、订阅容器
                // 已释放等场景不得把留痕异常替换掉原异常、破坏「返回原值」降级
                try
                {
                    UnprotectFailed?.Invoke(DescribeCiphertext(value), ex);
                }
                catch
                {
                    // 留痕失败不影响读路径降级
                }

                return value;
            }
        }

        /// <summary>脱敏的密文描述：purpose 非密可运维定位，payload 不透出</summary>
        private static string DescribeCiphertext(string value)
        {
            var body = value.Substring(Prefix.Length);
            var separator = body.IndexOf(':');
            var purpose = separator > 0 ? body.Substring(0, separator) : "<malformed>";

            return $"purpose={purpose},len={value.Length}";
        }

        private static IDataProtector? GetProtector(string purpose)
        {
            return _provider?.CreateProtector(MasterPurpose).CreateProtector(purpose);
        }
    }
}
