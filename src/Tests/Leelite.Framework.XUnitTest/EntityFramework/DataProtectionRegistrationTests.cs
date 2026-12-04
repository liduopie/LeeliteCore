#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Leelite.Framework.XUnitTest.TestInfrastructure;

using Xunit;

namespace Leelite.Framework.XUnitTest.EntityFramework
{
    /// <summary>
    /// AddLeeliteDataProtection 注册单测：应用名固定 "Leelite"（多宿主共享密钥，
    /// 才能互相解密 ProtectedStringConverter 的 dp: 密文与登录 cookie）；
    /// DataProtection:KeyDirectory 配置后密钥持久化到该目录；未配置时打 Warning
    /// 且不抛（密钥不持久化——容器重启后受保护数据与登录 cookie 失效）。
    /// </summary>
    public class DataProtectionRegistrationTests
    {
        [Fact]
        public void Host_Provider_Does_Not_Set_Application_Name()
        {
            // 宿主级 DataProtection 保持默认判别名（各宿主互不互通——认证 cookie
            // 不跨宿主解密）；dp: 密文的跨宿主互解走 ProtectedStringConverter 的
            // 专用 provider（见 ProtectedStringConverterTests 的隔离用例）
            var services = new ServiceCollection();
            services.AddLeeliteDataProtection(BuildConfiguration(new Dictionary<string, string?>()));

            using var provider = services.BuildServiceProvider();

            Assert.Null(
                provider.GetRequiredService<IOptions<DataProtectionOptions>>().Value.ApplicationDiscriminator);
        }

        [Fact]
        public void Configured_KeyDirectory_Persists_Key_Files()
        {
            var keyDirectory = Path.Combine(Path.GetTempPath(), "leelite-dp-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var services = new ServiceCollection();
                services.AddLeeliteDataProtection(BuildConfiguration(new Dictionary<string, string?>
                {
                    ["DataProtection:KeyDirectory"] = keyDirectory,
                }));

                using var provider = services.BuildServiceProvider();

                // Protect 一次触发密钥创建
                var protector = provider.GetRequiredService<IDataProtectionProvider>().CreateProtector("test");
                protector.Protect("payload");

                Assert.True(Directory.GetFiles(keyDirectory, "*.xml").Any());
            }
            finally
            {
                if (Directory.Exists(keyDirectory))
                {
                    Directory.Delete(keyDirectory, recursive: true);
                }
            }
        }

        [Fact]
        public void Missing_KeyDirectory_Logs_Warning_And_Does_Not_Throw()
        {
            var logger = new RecordingLogger();
            var services = new ServiceCollection();

            var exception = Record.Exception(() =>
                services.AddLeeliteDataProtection(BuildConfiguration(new Dictionary<string, string?>()), logger));

            Assert.Null(exception);
            Assert.Contains(
                logger.Entries,
                e => e.Level == LogLevel.Warning && e.Message.Contains("DataProtection:KeyDirectory"));
        }

        [Fact]
        public void Null_Configuration_Is_Accepted_Like_AddLeeliteAuthorization()
        {
            // 与同文件 AddLeeliteAuthorization 的「允许为 null」契约一致
            var services = new ServiceCollection();

            var exception = Record.Exception(() => services.AddLeeliteDataProtection(null));

            Assert.Null(exception);
        }

        [Fact]
        public void Key_Directory_Not_Writable_Fails_At_Startup_Not_First_Write()
        {
            // 配置指向一个已存在的**文件**路径：启动期探测（创建目录 + 写删临时
            // 文件）抛 InvalidOperationException——经 HostManager.Start 置退出码 1，
            // 而不是首个登录/首条敏感写入时才 500
            var filePath = Path.Combine(Path.GetTempPath(), "leelite-dp-probe-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(filePath, "i am a file, not a directory");
            try
            {
                var services = new ServiceCollection();

                var exception = Record.Exception(() =>
                    services.AddLeeliteDataProtection(BuildConfiguration(new Dictionary<string, string?>
                    {
                        ["DataProtection:KeyDirectory"] = filePath,
                    })));

                Assert.IsType<InvalidOperationException>(exception);
                Assert.Contains("不可写", exception!.Message);
            }
            finally
            {
                File.Delete(filePath);
            }
        }

        /// <summary>内存配置源（key 可为 null 注解，项目惯例见 LeeliteAuthorizationTests）</summary>
        private static IConfiguration BuildConfiguration(Dictionary<string, string?> settings)
            => new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }
}
