using System;
using System.Security.Cryptography;

namespace Leelite.Modules.MultiTenant.Authentication
{
    /// <summary>
    /// 租户用户密码哈希：PBKDF2（Rfc2898，SHA-256），存储格式
    /// iterations.hex-salt.hex-hash。创建与验证共用，保证格式单一来源。
    /// </summary>
    public static class TenantPasswordHasher
    {
        private const int SaltSize = 16;
        private const int HashSize = 32;
        private const int Iterations = 100_000;

        public static string Hash(string password)
        {
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

            return $"{Iterations}.{Convert.ToHexString(salt)}.{Convert.ToHexString(hash)}";
        }

        public static bool Verify(string password, string storedHash)
        {
            if (string.IsNullOrEmpty(storedHash))
                return false;

            var parts = storedHash.Split('.');
            if (parts.Length != 3)
                return false;

            var iterations = int.Parse(parts[0]);
            var salt = Convert.FromHexString(parts[1]);
            var expected = Convert.FromHexString(parts[2]);

            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);

            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
    }
}
