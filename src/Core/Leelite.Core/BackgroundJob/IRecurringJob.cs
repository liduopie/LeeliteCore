using Hangfire;
using Hangfire.Server;

namespace Leelite.Core.BackgroundJob
{
    /// <summary>
    /// Provides a unified interface to build hangfire <see cref="RecurringJob"/>, similar to quartz.net.
    /// </summary>
    public interface IRecurringJob
    {
        /// <summary>
        /// Execute the <see cref="RecurringJob"/>.
        /// 实现应把 <paramref name="context"/> 的 CancellationToken.ShutdownToken
        /// （Hangfire 注入的链接令牌：服务器停机与作业中止时触发，没有按执行
        /// 时长的超时取消）透传给服务层与逐租户执行器，在租户边界提前结束当前一轮。
        /// </summary>
        /// <param name="context">The context to <see cref="PerformContext"/>.</param>
        void Execute(PerformContext context);
    }
}
