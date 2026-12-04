#nullable enable
using System;
using System.Collections.Generic;

using Leelite.Commons.Host;
using Leelite.Framework.XUnitTest.TestInfrastructure;

using Microsoft.Extensions.Logging;

using Xunit;

namespace Leelite.Framework.XUnitTest.Hosting
{
    /// <summary>
    /// HostManager 启动失败路径单测：ReportStartFailure（internal，Start 的 catch
    /// 调用）须 LogError 记录完整异常并置非零退出码——Main 正常返回时进程以
    /// Environment.ExitCode 结束，容器编排据此判定崩溃重启。Start 本身会真的
    /// 构建宿主，不在单测中运行。退出码是进程级状态：用例保存原值并在 finally
    /// 恢复，避免污染测试宿主进程。
    /// </summary>
    public class HostManagerStartFailureTests
    {
        [Fact]
        public void ReportStartFailure_Logs_Error_With_Exception_And_Sets_ExitCode_One()
        {
            var logger = new RecordingLogger();
            var originalLogger = HostManager.Logger;
            var originalExitCode = Environment.ExitCode;
            var failure = new InvalidOperationException("listen port in use");
            HostManager.Logger = logger;

            try
            {
                HostManager.ReportStartFailure(failure);

                var error = Assert.Single(logger.Entries, e => e.Level == LogLevel.Error);
                Assert.Equal(failure, error.Exception);
                Assert.Equal(1, Environment.ExitCode);
            }
            finally
            {
                Environment.ExitCode = originalExitCode;
                HostManager.Logger = originalLogger;
            }
        }
    }
}
