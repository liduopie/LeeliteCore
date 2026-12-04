#nullable enable
using System;
using System.IO;
using System.Security.Cryptography;

using Leelite.Framework.EntityFramework.Encryption;
using Leelite.Framework.XUnitTest.TestInfrastructure;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace Leelite.Framework.XUnitTest.Encryption
{
    /// <summary>
    /// ProtectedStringConverter 解密失败可见性单测：跨密钥解密失败时经静态回调
    /// UnprotectFailed 留痕——描述只含 purpose 与密文长度（不含密文全文），返回值
    /// 保持既有语义（原密文原样返回，读路径不崩）。转换器与回调都是静态状态，
    /// 用例结束在 finally 里复位，避免污染其他用例；与订阅用例同 collection 串行，
    /// 防止并行用例的 Init 复位互相踩踏。
    /// </summary>
    [Collection(TestCollections.ProtectedStringConverterStaticState)]
    public class ProtectedStringConverterTests
    {
        [Fact]
        public void Unprotect_With_Foreign_Key_Invokes_Callback_And_Returns_Ciphertext()
        {
            // 用 A 密钥环加密（经 ValueConverter 写侧入口产生 dp: 前缀密文）
            var converter = ProtectedStringConverter.For("test.secret");
            ProtectedStringConverter.Init(new EphemeralDataProtectionProvider());
            var ciphertext = (string)converter.ConvertToProvider("PLAINTEXT-SECRET-42")!;

            var originalCallback = ProtectedStringConverter.UnprotectFailed;
            string? receivedDescription = null;
            Exception? receivedException = null;
            ProtectedStringConverter.UnprotectFailed = (description, ex) =>
            {
                receivedDescription = description;
                receivedException = ex;
            };

            try
            {
                // 换 B 密钥环（新 ephemeral provider，密钥独立）→ 解密必失败
                ProtectedStringConverter.Init(new EphemeralDataProtectionProvider());

                var result = (string)converter.ConvertFromProvider(ciphertext)!;

                // 既有语义：失败返回原密文，读路径不崩
                Assert.Equal(ciphertext, result);

                // 新语义：回调被调用，异常原样透传
                Assert.NotNull(receivedException);
                Assert.IsType<CryptographicException>(receivedException);

                // 描述可运维定位（purpose + 长度），不泄露明文与密文 payload
                Assert.NotNull(receivedDescription);
                Assert.Contains("purpose=test.secret", receivedDescription);
                Assert.Contains("len=", receivedDescription);
                Assert.DoesNotContain("PLAINTEXT-SECRET-42", receivedDescription);
                // 整段密文（含 payload base64）不在描述里
                Assert.DoesNotContain(ciphertext, receivedDescription);
            }
            finally
            {
                ProtectedStringConverter.UnprotectFailed = originalCallback;
                ProtectedStringConverter.Init(null!);
            }
        }

        [Fact]
        public void Unprotect_With_Plaintext_Value_Does_Not_Invoke_Callback()
        {
            // 无 dp: 前缀的历史明文走兼容直通路径，不得误报解密失败
            var converter = ProtectedStringConverter.For("test.secret");
            ProtectedStringConverter.Init(new EphemeralDataProtectionProvider());

            var originalCallback = ProtectedStringConverter.UnprotectFailed;
            var invoked = false;
            ProtectedStringConverter.UnprotectFailed = (_, _) => invoked = true;

            try
            {
                var result = (string)converter.ConvertFromProvider("legacy-plaintext")!;

                Assert.Equal("legacy-plaintext", result);
                Assert.False(invoked);
            }
            finally
            {
                ProtectedStringConverter.UnprotectFailed = originalCallback;
                ProtectedStringConverter.Init(null!);
            }
        }

        [Fact]
        public void Throwing_Subscriber_Does_Not_Break_Fallback_Return()
        {
            // 订阅者抛异常（日志 provider 失效等）不得把留痕异常替换掉原异常、
            // 破坏「失败返回原密文」的降级语义
            var converter = ProtectedStringConverter.For("test.secret");
            ProtectedStringConverter.Init(new EphemeralDataProtectionProvider());
            var ciphertext = (string)converter.ConvertToProvider("PLAINTEXT-SECRET-42")!;

            var originalCallback = ProtectedStringConverter.UnprotectFailed;
            ProtectedStringConverter.UnprotectFailed = (_, _) =>
                throw new InvalidOperationException("log provider exploded");

            try
            {
                ProtectedStringConverter.Init(new EphemeralDataProtectionProvider());

                var exception = Record.Exception(
                    () => converter.ConvertFromProvider(ciphertext));

                Assert.Null(exception);
                Assert.Equal(ciphertext, (string)converter.ConvertFromProvider(ciphertext)!);
            }
            finally
            {
                ProtectedStringConverter.UnprotectFailed = originalCallback;
                ProtectedStringConverter.Init(null!);
            }
        }

        [Fact]
        public void Standalone_Provider_Uses_Fixed_Application_Name()
        {
            // InitStandalone（临时目录分支）创建的专用 provider 与显式以
            // StandaloneApplicationName + 同目录创建的 provider 能互解——行为性
            // 证明专用 provider 的应用名确为固定值。用临时目录而非依赖 $HOME 的
            // 默认密钥位置：无 HOME 的环境（CI 容器）下默认位置是 ephemeral、
            // 两个独立 provider 无法互解，断言会假红
            var keyDirectory = Path.Combine(Path.GetTempPath(), "leelite-dp-standalone-" + Guid.NewGuid().ToString("N"));
            try
            {
                ProtectedStringConverter.InitStandalone(keyDirectory);
                var converter = ProtectedStringConverter.For("probe.purpose");
                var ciphertext = (string)converter.ConvertToProvider("PLAINTEXT-SECRET-42")!;

                var twin = DataProtectionProvider.Create(
                    new DirectoryInfo(keyDirectory),
                    builder => builder.SetApplicationName(ProtectedStringConverter.StandaloneApplicationName));
                var payload = ciphertext.Substring("dp:probe.purpose:".Length);

                // 同目录同应用名同 purpose：可解（应用名一致 → purpose 链一致）
                var decrypted = twin.CreateProtector("Leelite.ProtectedString")
                    .CreateProtector("probe.purpose")
                    .Unprotect(payload);

                Assert.Equal("PLAINTEXT-SECRET-42", decrypted);
            }
            finally
            {
                ProtectedStringConverter.Init(null!);
                if (Directory.Exists(keyDirectory))
                {
                    Directory.Delete(keyDirectory, recursive: true);
                }
            }
        }

        [Fact]
        public void Standalone_Provider_Ciphertext_Is_Opaque_To_Host_Provider_And_Vice_Versa()
        {
            // 专用 provider（固定应用名）与宿主级 provider（默认判别名）处于不同
            // 保护域：dp: 密文的跨宿主互解只走专用 provider，认证 cookie 不跨宿主。
            // 两者共用同一临时目录（生产形态：密钥环共享、应用名不同 → purpose
            // 链不同）——隔离只反映应用名差异
            var keyDirectory = Path.Combine(Path.GetTempPath(), "leelite-dp-host-" + Guid.NewGuid().ToString("N"));
            var hostServices = new ServiceCollection();
            hostServices.AddDataProtection()
                .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));
            var hostContainer = hostServices.BuildServiceProvider();
            var hostProvider = hostContainer.GetRequiredService<IDataProtectionProvider>();

            try
            {
                ProtectedStringConverter.InitStandalone(keyDirectory);
                var converter = ProtectedStringConverter.For("probe.purpose");
                var ciphertext = (string)converter.ConvertToProvider("PLAINTEXT-SECRET-42")!;
                var payload = ciphertext.Substring("dp:probe.purpose:".Length);

                var hostCipher = hostProvider.CreateProtector("Leelite.ProtectedString")
                    .CreateProtector("probe.purpose")
                    .Protect("HOST-PLAINTEXT");

                // 专用 provider 的密文，宿主级 provider 解不开
                Assert.Throws<CryptographicException>(
                    () => hostProvider.CreateProtector("Leelite.ProtectedString")
                        .CreateProtector("probe.purpose")
                        .Unprotect(payload));

                // 宿主级 provider 的密文，专用 provider 也解不开（反之亦然）——
                // 转换器读路径是降级语义：解不开不抛、返回原密文占位且不透出明文
                var result = (string)converter.ConvertFromProvider(
                    $"dp:probe.purpose:{hostCipher}")!;

                Assert.Equal($"dp:probe.purpose:{hostCipher}", result);
                Assert.DoesNotContain("HOST-PLAINTEXT", result);
            }
            finally
            {
                ProtectedStringConverter.Init(null!);
                hostContainer.Dispose();
                if (Directory.Exists(keyDirectory))
                {
                    Directory.Delete(keyDirectory, recursive: true);
                }
            }
        }
    }
}
