using System;
using System.Collections.Generic;

namespace Leelite.Core.BackgroundJob
{
    /// <summary>
    /// Hangfire 装配选项（配置节 <c>Hangfire</c>）。由 Hangfire 模块绑定
    /// （services.Configure&lt;HangfireOptions&gt;），JobsService 经 IOptions
    /// 读取监听队列做注册前校验——两者同在 Leelite.Core，依赖方向不变。
    /// </summary>
    public class HangfireOptions
    {
        /// <summary>配置节名</summary>
        public const string SectionName = "Hangfire";

        /// <summary>是否启动处理 server。false 时仅注册 Hangfire 服务与面板（面板供只读查看），不消费任务</summary>
        public bool EnableServer { get; set; } = true;

        /// <summary>
        /// 本宿主监听的队列。默认全监听（<see cref="HangfireQueues.All"/>）：
        /// 框架 Job 已迁移到 framework/message 队列，未配置队列的宿主
        /// （如 AppHost）不能因漏配导致 Outbox 派发与消息中心定时任务停摆。
        /// 注意：配置 <c>"Queues": []</c> 经 JSON 绑定不会清空本属性
        /// （JSON 空数组不产生任何配置键，初始化器默认值得以保留）——
        /// 需要宿主不消费任何队列时请配置 <c>EnableServer = false</c>，不要写空数组。
        /// </summary>
        public List<string> Queues { get; set; } = new List<string>(HangfireQueues.All);

        /// <summary>处理 server 名称；空 = 入口程序集名（见 <see cref="ResolveServerName"/>）</summary>
        public string ServerName { get; set; } = string.Empty;

        /// <summary>是否挂载 Hangfire 面板</summary>
        public bool DashboardEnabled { get; set; } = true;

        /// <summary>面板是否要求 Admin 角色（过滤器行为见 LeeliteDashboardAuthorizationFilter）</summary>
        public bool DashboardRequireAdminRole { get; set; } = true;

        /// <summary>
        /// ServerName 回落纯函数：配置值为空/空白时取入口程序集名，
        /// 多 server 共库时以程序集名区分 worker 归属。
        /// </summary>
        public static string ResolveServerName(string configuredServerName, string entryAssemblyName)
        {
            return string.IsNullOrWhiteSpace(configuredServerName)
                ? entryAssemblyName
                : configuredServerName;
        }
    }
}
