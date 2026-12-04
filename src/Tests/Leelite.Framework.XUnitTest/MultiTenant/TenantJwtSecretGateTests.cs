using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

using Leelite.Modules.MultiTenant.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using Xunit;

namespace Leelite.Framework.XUnitTest.MultiTenant
{
    /// <summary>
    /// 租户 JWT Secret 生产门禁单测：
    /// 1. 纯函数 GetInsecureSecretReasons——开发默认值/null/空白/过短/占位标记
    ///    （&lt;TODO、dev-only、-dev-、local-only、change-me，忽略大小写）判不安全，
    ///    恰好 32 字符与标准 base64 随机密钥（openssl rand -base64 48 同字符集）判安全；
    /// 2. AddMultiTenantAuth 注册路径——Production + 不安全密钥 fail-fast
    ///    （InvalidOperationException 消息含配置键 MultiTenant:Jwt:Secret）、
    ///    非 Production + 不安全仅 LogWarning 不拒启、Production + 安全密钥正常注册。
    /// 直接构造 ServiceCollection + 内存 IConfiguration + 最小 IHostEnvironment
    /// 测试替身，不启动宿主。
    /// </summary>
    public class TenantJwtSecretGateTests
    {
        private const string SecretConfigKey = "MultiTenant:Jwt:Secret";

        #region 纯函数 GetInsecureSecretReasons

        [Fact]
        public void Default_Dev_Secret_Is_Insecure()
        {
            var reasons = TenantJwtOptions.GetInsecureSecretReasons(TenantJwtOptions.DefaultDevSecret);

            Assert.NotEmpty(reasons);
            // 默认值必须命中「等于开发默认密钥」这条原因
            Assert.Contains(reasons, r => r.Contains("默认"));
        }

        [Fact]
        public void Null_Secret_Is_Insecure()
        {
            var reasons = TenantJwtOptions.GetInsecureSecretReasons(null);

            Assert.NotEmpty(reasons);
            Assert.Contains(reasons, r => r.Contains("空白"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Blank_Secret_Is_Insecure(string secret)
        {
            Assert.NotEmpty(TenantJwtOptions.GetInsecureSecretReasons(secret));
        }

        [Fact]
        public void Secret_Shorter_Than_32_Is_Insecure()
        {
            var reasons = TenantJwtOptions.GetInsecureSecretReasons(new string('x', 31));

            Assert.NotEmpty(reasons);
            // 长度原因必须写明最小要求 32
            Assert.Contains(reasons, r => r.Contains("32"));
        }

        [Fact]
        public void Todo_Placeholder_Secret_Is_Insecure()
        {
            // 仓内生产配置模板的原值（appsettings.Production.json）
            var secret = "<TODO openssl rand -base64 48 生成>";

            Assert.NotEmpty(TenantJwtOptions.GetInsecureSecretReasons(secret));
        }

        [Fact]
        public void Dev_Placeholder_Secret_With_Dev_Marker_Is_Insecure()
        {
            // 仓内开发占位值（长度足够、不等于默认值），只靠「默认值/长度」两条拦不住，
            // 必须靠占位标记命中
            var secret = "inquiry-dev-tenant-jwt-secret-local-only-x7f2!!";

            Assert.NotEmpty(TenantJwtOptions.GetInsecureSecretReasons(secret));
        }

        [Theory]
        [InlineData("<todo openssl rand -base64 48 generate-placeholder>", "<TODO")]
        [InlineData("xxxxxxxxxxxxxxxxdev-onlyxxxxxxxxxxxxxxxxxx", "dev-only")]
        [InlineData("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxx-dev-xxxxxxxxxxxxxxxxx", "-dev-")]
        [InlineData("LOCAL-ONLY-PLACEHOLDER-KEY-FOR-TEST-000000000000", "local-only")]
        [InlineData("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxCHANGE-MExxxxxxxxxxxxxxxxxxxx", "change-me")]
        public void Placeholder_Markers_Are_Case_Insensitive(string secret, string marker)
        {
            // 每条数据长度足够且只命中一个标记：恰好一条原因且就是该标记——
            // 删掉任何一个标记都会让对应用例变红
            var reasons = TenantJwtOptions.GetInsecureSecretReasons(secret);

            var reason = Assert.Single(reasons);
            Assert.Contains(marker, reason);
        }

        [Fact]
        public void Secret_Of_Exactly_Min_Length_Is_Safe()
        {
            // 边界：恰好 32 个无占位标记的字符即达标（判定须是 < 而非 <=）
            Assert.Empty(TenantJwtOptions.GetInsecureSecretReasons(new string('x', TenantJwtOptions.MinSecretLength)));
        }

        [Fact]
        public void Strong_Base64_Secret_Is_Safe()
        {
            // 与推荐生成方式 openssl rand -base64 48 同字符集、同长度
            //（48 字节 → 64 字符 base64；标准 base64 不含 '-' 与 '<'，不会被误伤）
            var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

            Assert.Empty(TenantJwtOptions.GetInsecureSecretReasons(secret));
        }

        #endregion

        #region 注册路径（Production 门禁 / 非 Production 警告）

        [Fact]
        public void Production_With_Missing_Config_Falls_Back_To_Default_And_Throws()
        {
            // 配置节缺失 → 绑定回落属性默认值（开发密钥）→ 生产 fail-fast
            var services = new ServiceCollection();

            var ex = Assert.Throws<InvalidOperationException>(
                () => services.AddMultiTenantAuth(BuildConfiguration(null), Prod()));

            Assert.Contains(SecretConfigKey, ex.Message);
            // 消息须写明命中的原因，并给出补救指引（推荐生成命令）
            Assert.Contains("默认", ex.Message);
            Assert.Contains("openssl rand -base64 48", ex.Message);
        }

        [Fact]
        public void Production_With_Todo_Placeholder_Secret_Throws()
        {
            var services = new ServiceCollection();
            var configuration = BuildConfiguration("<TODO openssl rand -base64 48 生成>");

            var ex = Assert.Throws<InvalidOperationException>(
                () => services.AddMultiTenantAuth(configuration, Prod()));

            Assert.Contains(SecretConfigKey, ex.Message);
            Assert.Contains("<TODO", ex.Message);
        }

        [Fact]
        public void Production_With_Short_Secret_Throws()
        {
            var services = new ServiceCollection();
            var configuration = BuildConfiguration(new string('x', 31));

            var ex = Assert.Throws<InvalidOperationException>(
                () => services.AddMultiTenantAuth(configuration, Prod()));

            Assert.Contains(SecretConfigKey, ex.Message);
            Assert.Contains("32", ex.Message);
        }

        [Fact]
        public void Production_With_Strong_Base64_Secret_Registers_Scheme()
        {
            var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
            var services = new ServiceCollection();

            services.AddMultiTenantAuth(BuildConfiguration(secret), Prod());

            var jwtBearer = BuildJwtBearerOptions(services);

            // 密钥安全 → 签名密钥按配置值注册（绑定链路未被门禁破坏）
            var key = Assert.IsType<SymmetricSecurityKey>(jwtBearer.TokenValidationParameters.IssuerSigningKey);
            Assert.Equal(secret, Encoding.UTF8.GetString(key.Key));
        }

        [Fact]
        public void Production_With_Min_Length_Secret_Registers_Scheme()
        {
            // 边界：恰好 32 字符在生产放行
            var services = new ServiceCollection();

            services.AddMultiTenantAuth(BuildConfiguration(new string('x', TenantJwtOptions.MinSecretLength)), Prod());

            AssertSchemeRegistered(BuildJwtBearerOptions(services));
        }

        [Fact]
        public void Development_With_Insecure_Secret_Does_Not_Throw_And_Registers_Scheme()
        {
            var services = new ServiceCollection();
            var configuration = BuildConfiguration(TenantJwtOptions.DefaultDevSecret);

            services.AddMultiTenantAuth(configuration, Dev());

            var jwtBearer = BuildJwtBearerOptions(services);

            AssertSchemeRegistered(jwtBearer);
            Assert.Equal("leelite.multitenant", jwtBearer.TokenValidationParameters.ValidIssuer);
        }

        [Fact]
        public void Staging_With_Insecure_Secret_Does_Not_Throw()
        {
            // 门禁只拦 Production；其余环境（如 Staging）一律放行且方案照常注册
            var services = new ServiceCollection();
            var configuration = BuildConfiguration(TenantJwtOptions.DefaultDevSecret);

            services.AddMultiTenantAuth(configuration, new TestHostEnvironment("Staging"));

            AssertSchemeRegistered(BuildJwtBearerOptions(services));
        }

        [Fact]
        public void Development_With_Insecure_Secret_Logs_Warning()
        {
            var services = new ServiceCollection();
            var logger = new RecordingLogger();

            services.AddMultiTenantAuth(BuildConfiguration(TenantJwtOptions.DefaultDevSecret), Dev(), logger);

            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Warning, entry.Level);
            // 警告同样写明配置键与命中原因
            Assert.Contains(SecretConfigKey, entry.Message);
            Assert.Contains("默认", entry.Message);
        }

        #endregion

        // —— fixture ——

        /// <summary>构造只含 MultiTenant:Jwt:Secret 一个键的内存配置（secret 为 null 表示整节缺失）</summary>
        private static IConfiguration BuildConfiguration(string secret)
        {
            var values = secret == null
                ? new Dictionary<string, string>()
                : new Dictionary<string, string> { [SecretConfigKey] = secret };

            return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        }

        private static TestHostEnvironment Prod() => new("Production");

        private static TestHostEnvironment Dev() => new("Development");

        /// <summary>
        /// 构建容器并取出 TenantBearer scheme 的 JwtBearer 配置。注意：scheme 未注册时
        /// OptionsMonitor 同样返回一个默认实例（非 null），所以调用方不能以「非 null」
        /// 判定注册成功——须用 AssertSchemeRegistered 断言验证参数。
        /// </summary>
        private static JwtBearerOptions BuildJwtBearerOptions(IServiceCollection services)
        {
            using var provider = services.BuildServiceProvider();
            return provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(TenantAuthDefaults.SchemeName);
        }

        /// <summary>断言 JwtBearer 方案确已注册：默认实例没有签名密钥与签发者</summary>
        private static void AssertSchemeRegistered(JwtBearerOptions options)
        {
            Assert.NotNull(options.TokenValidationParameters?.IssuerSigningKey);
            Assert.False(string.IsNullOrEmpty(options.TokenValidationParameters.ValidIssuer));
        }

        /// <summary>最小 IHostEnvironment 测试替身：只控制环境名</summary>
        private sealed class TestHostEnvironment : IHostEnvironment
        {
            public TestHostEnvironment(string environmentName)
            {
                EnvironmentName = environmentName;
            }

            public string EnvironmentName { get; set; }

            public string ApplicationName { get; set; } = "Leelite.Test";

            public string ContentRootPath { get; set; } = "/";

            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }

        /// <summary>捕获日志的测试替身：验证非 Production 不安全密钥走 LogWarning</summary>
        private sealed class RecordingLogger : ILogger
        {
            public List<(LogLevel Level, string Message)> Entries { get; } = new();

            public IDisposable BeginScope<TState>(TState state)
                where TState : notnull
                => new NullScope();

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
                => Entries.Add((logLevel, formatter(state, exception)));

            private sealed class NullScope : IDisposable
            {
                public void Dispose()
                {
                }
            }
        }
    }
}
