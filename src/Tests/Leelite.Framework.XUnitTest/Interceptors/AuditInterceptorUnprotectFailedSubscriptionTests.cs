#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

using Leelite.Framework.EntityFramework.Encryption;
using Leelite.Framework.EntityFramework.Interceptors;
using Leelite.Framework.XUnitTest.TestInfrastructure;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Xunit;

namespace Leelite.Framework.XUnitTest.Interceptors
{
    /// <summary>
    /// AddAuditInterceptor 订阅 UnprotectFailed 的幂等性单测：MultiTenant / Inquiry /
    /// Hub 三处调用 AddAuditInterceptor()，TryAddSingleton 保证单容器只注册一次、
    /// 工厂委托只在单例首次构造时执行一次；TrySubscribeUnprotectFailed 保证多容器
    /// 解析时后到者不覆盖先到者（已释放容器的回调不反超活容器）。多次调用后触发
    /// 一次解密失败只记一条 LogError，且日志描述不含密文全文。
    /// </summary>
    [Collection(TestCollections.ProtectedStringConverterStaticState)]
    public class AuditInterceptorUnprotectFailedSubscriptionTests
    {
        [Fact]
        public void Multiple_AddAuditInterceptor_Calls_Log_Single_Error_Per_Failure()
        {
            var logger = new RecordingLogger();
            var originalCallback = ProtectedStringConverter.UnprotectFailed;

            // 先清空：本用例必须从未订阅状态开始（其他用例解析拦截器后残留的
            // 回调会让 TrySubscribe 返回 false、工厂订阅失效——顺序依赖消除）
            ProtectedStringConverter.UnprotectFailed = null;

            var services = new ServiceCollection();
            services.AddLogging(logging => logging.AddProvider(new WrappingLoggerProvider(logger)));
            services.AddAuditInterceptor();
            services.AddAuditInterceptor();
            services.AddAuditInterceptor();

            using var provider = services.BuildServiceProvider();

            // 解析拦截器触发工厂委托（订阅发生点）
            provider.GetRequiredService<AuditSaveChangesInterceptor>();

            try
            {
                // 以真实触发时转换器传入的描述形状（DescribeCiphertext 输出：
                // purpose + 长度，不含密文 payload）触发一次失败；
                // 「描述不含密文全文」的守卫由真实链路用例
                // ProtectedStringConverterTests.Unprotect_With_Foreign_Key... 承担
                ProtectedStringConverter.UnprotectFailed?.Invoke(
                    "purpose=datasource.auth-config,len=64",
                    new CryptographicException("payload key mismatch"));

                var errors = logger.Entries.Where(e => e.Level == LogLevel.Error).ToList();

                // 只订阅一次：多次 AddAuditInterceptor 后一次失败仅一条 Error
                Assert.Single(errors);
                Assert.NotNull(errors[0].Exception);
                Assert.Contains("purpose=datasource.auth-config", errors[0].Message);
                Assert.Contains("len=64", errors[0].Message);
            }
            finally
            {
                ProtectedStringConverter.UnprotectFailed = originalCallback;
            }
        }

        [Fact]
        public void Second_Container_Resolution_Does_Not_Overwrite_First_Subscriber()
        {
            var firstLogger = new RecordingLogger();
            var secondLogger = new RecordingLogger();
            var originalCallback = ProtectedStringConverter.UnprotectFailed;

            try
            {
                // 先清空：确保本用例从「未订阅」状态开始（不受其他用例残留影响）
                ProtectedStringConverter.UnprotectFailed = null;

                using var firstProvider = BuildProviderWithLogger(firstLogger);
                firstProvider.GetRequiredService<AuditSaveChangesInterceptor>();

                using var secondProvider = BuildProviderWithLogger(secondLogger);
                secondProvider.GetRequiredService<AuditSaveChangesInterceptor>();

                // 触发一次失败：只有先订阅的容器记日志（TrySubscribe 后到不覆盖先到，
                // 已释放/后解析的容器不反超）
                ProtectedStringConverter.UnprotectFailed?.Invoke(
                    "purpose=probe,len=16",
                    new CryptographicException("mismatch"));

                Assert.Single(firstLogger.Entries.Where(e => e.Level == LogLevel.Error));
                Assert.DoesNotContain(secondLogger.Entries, e => e.Level == LogLevel.Error);
            }
            finally
            {
                ProtectedStringConverter.UnprotectFailed = originalCallback;
            }
        }

        /// <summary>注册日志 provider 与审计拦截器的最小容器</summary>
        private static ServiceProvider BuildProviderWithLogger(RecordingLogger logger)
        {
            var services = new ServiceCollection();
            services.AddLogging(logging => logging.AddProvider(new WrappingLoggerProvider(logger)));
            services.AddAuditInterceptor();
            return services.BuildServiceProvider();
        }

        /// <summary>把 RecordingLogger 挂进日志管线的最小 provider 替身</summary>
        private sealed class WrappingLoggerProvider : ILoggerProvider
        {
            private readonly RecordingLogger _logger;

            public WrappingLoggerProvider(RecordingLogger logger)
            {
                _logger = logger;
            }

            public ILogger CreateLogger(string categoryName) => _logger;

            public void Dispose() { }
        }
    }
}
