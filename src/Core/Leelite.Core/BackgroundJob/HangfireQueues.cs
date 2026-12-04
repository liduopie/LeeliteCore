using System.Collections.Generic;

namespace Leelite.Core.BackgroundJob
{
    /// <summary>
    /// 框架统一队列常量：所有 <see cref="RecurringJobAttribute"/> 与
    /// <see cref="HangfireOptions.Queues"/> 一律引用此处，避免队列名散落硬编码。
    /// </summary>
    public static class HangfireQueues
    {
        /// <summary>默认队列（Hangfire 内建默认）</summary>
        public const string Default = "default";

        /// <summary>框架自身定时任务队列（如 Outbox 发件箱派递）</summary>
        public const string Framework = "framework";

        /// <summary>消息中心定时任务队列</summary>
        public const string MessageCenter = "message";

        /// <summary>全部框架队列（只读），供 HangfireOptions 默认值与校验回落共用</summary>
        public static readonly IReadOnlyList<string> All = new[]
        {
            Default,
            Framework,
            MessageCenter,
        };
    }
}
