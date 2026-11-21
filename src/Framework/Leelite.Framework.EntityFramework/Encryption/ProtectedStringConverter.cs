using System;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Leelite.Framework.EntityFramework.Encryption
{
    /// <summary>
    /// 敏感字段透明加密转换器（基于 ASP.NET Core DataProtection key 管理/轮换）：
    /// 写库 Protect、读库 Unprotect。密文格式 <c>dp:{purpose}:{base64}</c>——
    /// purpose 内嵌使读侧可重建隔离 protector。兼容语义：无前缀的值视为历史
    /// 明文原样返回（存量数据平滑过渡）；provider 不可用时（设计期建模/迁移）
    /// 退化为恒等转换。宿主启动时调用 Init 接入数据保护提供者。
    /// 注意：加密后字段不可做数据库侧等值/模糊查询，仅适合整存整取的敏感值。
    /// </summary>
    public static class ProtectedStringConverter
    {
        private const string Prefix = "dp:";
        private const string MasterPurpose = "Leelite.ProtectedString";

        private static IDataProtectionProvider? _provider;

        /// <summary>宿主启动时接入数据保护提供者（UseLeeliteWebCore 内调用）</summary>
        public static void Init(IDataProtectionProvider provider)
        {
            _provider = provider;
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
            catch (Exception)
            {
                // 密钥轮换丢失等场景：返回原密文（上层可见异常标记）优于读崩溃
                return value;
            }
        }

        private static IDataProtector? GetProtector(string purpose)
        {
            return _provider?.CreateProtector(MasterPurpose).CreateProtector(purpose);
        }
    }
}
