using System;
using System.Security.Cryptography;
using System.Text;

namespace Leelite.Modules.MultiTenant.MultiTenant
{
    /// <summary>
    /// ApiKey 哈希工具：SHA-256 → hex 小写（64 字符）。
    /// ApiKey 为高熵随机串（Guid N），无盐哈希足够——防库泄露后 Key 直读，
    /// 不承担低熵口令的彩虹表防护职责。
    /// </summary>
    public static class ApiKeyHasher
    {
        public static string Hash(string apiKey)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(apiKey));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
    }
}
