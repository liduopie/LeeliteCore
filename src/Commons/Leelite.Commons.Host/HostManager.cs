using System;

namespace Leelite.Commons.Host
{
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.Extensions.Logging;

    public static class HostManager
    {

        private static bool _running;

        static HostManager()
        {
            _running = false;
            Context = new HostContext();
            Restarting = false;

            var loggerFactory = LoggerFactory.Create(builder =>
            {
                builder.AddConsole();
            });
            Logger = loggerFactory.CreateLogger("HostManager");
        }

        public static HostContext Context { get; private set; }

        public static ILogger Logger { get; set; }

        public static bool Restarting { get; private set; }

        public static void Start(string[] args, Action<IHostBuilder> configure)
        {
            if (_running)
                return;

            _running = true;

            Logger.LogCritical("Host Starting");

            try
            {
                var _hostBuilder = Host.CreateDefaultBuilder(args).ConfigureHost();

                configure(_hostBuilder);

                Context.Host = _hostBuilder.Build();

                Context.Host.Run();
            }
            catch (Exception ex)
            {
                // 失败后复位运行标志：否则失败后再调 Start() 会静默返回、
                // Stop() 会对 null/已释放宿主调 StopAsync
                _running = false;

                // Build/Run 抛出（配置错误/端口占用等）：记录完整异常并置非零
                // 退出码——Main 的 catch 仅打印时进程以 Environment.ExitCode
                // 结束，容器编排据此判定崩溃重启；重抛保留原始栈。
                // 注意：数据库迁移失败不在此路径——DatabaseInitializeHostedService
                // 刻意吞掉单个上下文的迁移异常（无库环境也能启动，失败由日志与
                // 就绪探针暴露），宿主照常以退出码 0 运行
                ReportStartFailure(ex);

                throw;
            }
        }

        /// <summary>
        /// 启动失败的可测路径：LogError 记录完整异常 + 置 Environment.ExitCode = 1。
        /// internal 供单测直接验证（Start 本身会真的构建宿主，不进单测）
        /// </summary>
        internal static void ReportStartFailure(Exception ex)
        {
            Logger.LogError(ex, "Host 启动失败");
            Environment.ExitCode = 1;
        }

        public static void Stop()
        {
            if (!_running)
                return;

            _running = false;

            Logger.LogCritical("Host Stop");

            Context.Host.StopAsync();
        }

        public static void Restart()
        {
            Restarting = true;

            Stop();
        }
    }
}
