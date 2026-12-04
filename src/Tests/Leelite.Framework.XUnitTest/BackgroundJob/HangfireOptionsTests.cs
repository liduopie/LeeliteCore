using System;
using System.IO;
using System.Collections.Generic;

using Leelite.Core.BackgroundJob;

using Microsoft.Extensions.Configuration;

using Xunit;

namespace Leelite.Framework.XUnitTest.BackgroundJob
{
    /// <summary>
    /// HangfireOptions 单测：默认值（四项开关 + 队列恰为三个框架队列），
    /// ServerName 回落纯函数（空/空白回落入口程序集名），以及 JSON 绑定行为
    /// （"Queues": [] 不产生配置键，默认全监听得以保留）。
    /// 期望值与规格逐字一致，使用字面量而非实现常量，避免断言与实现共享同一出处。
    /// </summary>
    public class HangfireOptionsTests
    {
        [Fact]
        public void Defaults_Enable_Server_Dashboard_And_Admin_Role_Requirement()
        {
            var options = new HangfireOptions();

            Assert.True(options.EnableServer);
            Assert.True(options.DashboardEnabled);
            Assert.True(options.DashboardRequireAdminRole);
            // ServerName 空 = 入口程序集名
            Assert.Equal(string.Empty, options.ServerName);
        }

        [Fact]
        public void Default_Queues_Are_Exactly_The_Three_Framework_Queues()
        {
            var options = new HangfireOptions();

            // 默认全监听：框架/消息中心任务迁移到专用队列后，
            // 未配置队列的宿主仍能消费（Outbox 派发不能因漏配停摆）
            Assert.Equal(new[] { "default", "framework", "message" }, options.Queues);
        }

        [Fact]
        public void Resolve_Server_Name_Uses_Configured_Value_When_Set()
        {
            var resolved = HangfireOptions.ResolveServerName("worker-1", "AppHost");

            Assert.Equal("worker-1", resolved);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Resolve_Server_Name_Falls_Back_To_Entry_Assembly_Name_When_Blank(string configured)
        {
            var resolved = HangfireOptions.ResolveServerName(configured, "AppHost");

            Assert.Equal("AppHost", resolved);
        }

        [Fact]
        public void Resolve_Server_Name_Returns_Null_When_Entry_Assembly_Name_Is_Null()
        {
            // 入口程序集名可解析为 null 的防御性契约：配置值也为空时，
            // 回落结果为 null（透传入口名，由调用方语义决定）
            Assert.Null(HangfireOptions.ResolveServerName(string.Empty, null));
        }

        [Fact]
        public void Empty_Json_Array_Binding_Keeps_Default_All_Queues()
        {
            // 钉住真实绑定路径：JSON 的 "Queues": [] 不产生任何配置键，
            // 属性初始化器的默认全监听得以保留——绑定的结果不是空数组。
            // 要表达「不监听任何队列」请配置 EnableServer = false，不要写空数组。
            var path = Path.Combine(Path.GetTempPath(), $"leelite-hangfire-{Guid.NewGuid():N}.json");
            try
            {
                File.WriteAllText(path, "{ \"Hangfire\": { \"Queues\": [] } }");

                var configuration = new ConfigurationBuilder().AddJsonFile(path).Build();

                var options = configuration.GetSection(HangfireOptions.SectionName).Get<HangfireOptions>();

                Assert.NotNull(options);
                Assert.Equal(new[] { "default", "framework", "message" }, options.Queues);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
