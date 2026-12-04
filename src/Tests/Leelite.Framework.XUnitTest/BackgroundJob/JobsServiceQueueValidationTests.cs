using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Hangfire;
using Hangfire.Common;
using Hangfire.Server;
using Hangfire.States;

using Leelite.Core.BackgroundJob;
using Leelite.Core.BackgroundJob.Services;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Xunit;

namespace Leelite.Framework.XUnitTest.BackgroundJob
{
    /// <summary>
    /// JobsService 队列校验单测。纯函数 ValidateJobQueues：只校验 Enabled 的定时任务，
    /// 违规全部收集后一次性抛 InvalidOperationException（消息列出
    /// 类型名、RecurringJobId、队列名并指明配置键 Hangfire:Queues）。
    /// 另有 StartAsync 级用例钉住「校验先于注册、且在注册 try/catch 之外」——
    /// JobsService 直接实现 IHostedService，同步抛出经 Host.StartAsync 中止宿主启动。
    /// </summary>
    public class JobsServiceQueueValidationTests
    {
        /// <summary>构造一条定时任务声明（队列必填，构造函数保证非空）</summary>
        private static (Type, RecurringJobAttribute) Job(string recurringJobId, string queue, bool enabled = true)
        {
            var attr = new RecurringJobAttribute("*/1 * * * *", queue)
            {
                RecurringJobId = recurringJobId,
                Enabled = enabled,
            };
            return (typeof(DummyJob), attr);
        }

        private sealed class DummyJob { }

        [Fact]
        public void All_Enabled_Jobs_Served_Does_Not_Throw()
        {
            var jobs = new[]
            {
                Job("job-a", "default"),
                Job("job-b", "framework"),
                Job("job-c", "message"),
            };
            var allowed = new[] { "default", "framework", "message" };

            JobsService.ValidateJobQueues(jobs, allowed);
        }

        [Fact]
        public void Multiple_Violations_Are_Aggregated_In_Single_Exception_Message()
        {
            var jobs = new[]
            {
                Job("job-ok", "default"),
                Job("job-x", "queue-x"),
                Job("job-y", "queue-y"),
            };
            var allowed = new[] { "default" };

            var exception = Assert.Throws<InvalidOperationException>(
                () => JobsService.ValidateJobQueues(jobs, allowed));

            // 两个违规任务必须同时出现在同一条异常消息里（一次抛出，不是逐个抛）
            Assert.Contains("job-x", exception.Message);
            Assert.Contains("queue-x", exception.Message);
            Assert.Contains("job-y", exception.Message);
            Assert.Contains("queue-y", exception.Message);
            // 合规任务不应出现在违规清单里
            Assert.DoesNotContain("job-ok", exception.Message);
            // 消息指明配置键与修法
            Assert.Contains("Hangfire:Queues", exception.Message);
        }

        [Fact]
        public void Disabled_Job_Violation_Is_Ignored()
        {
            var jobs = new[] { Job("job-disabled", "queue-x", enabled: false) };
            var allowed = new[] { "default" };

            // Enabled = false 的任务只会被 RemoveIfExists，不监听其队列也无害
            JobsService.ValidateJobQueues(jobs, allowed);
        }

        [Fact]
        public void Empty_Allowed_Queues_Makes_Every_Enabled_Job_Violate()
        {
            // 纯函数契约用例：监听队列为空 = 本宿主不消费任何队列，任何 Enabled
            // 定时任务都永远不会被执行——一律判违规，使配置错误在启动时暴露。
            // 注意：真实 JSON 绑定路径到不了这个状态（"Queues": [] 不产生任何配置键，
            // 属性初始化器的默认全监听得以保留，见 HangfireOptionsTests.Empty_Json_Array_Binding_Keeps_Default_All_Queues）；
            // 需要宿主不消费任何队列时请配置 EnableServer = false（该分支整体跳过校验）。
            var jobs = new[]
            {
                Job("job-a", "default"),
                Job("job-b", "framework"),
            };

            var exception = Assert.Throws<InvalidOperationException>(
                () => JobsService.ValidateJobQueues(jobs, Array.Empty<string>()));

            Assert.Contains("job-a", exception.Message);
            Assert.Contains("job-b", exception.Message);
        }

        [Fact]
        public void No_Jobs_Does_Not_Throw()
        {
            JobsService.ValidateJobQueues(Array.Empty<(Type, RecurringJobAttribute)>(), new[] { "default" });
        }

        // —— 集成面：钉住「校验先于注册、且在注册 try/catch 之外」 ——
        // JobsService 直接实现 IHostedService（非 BackgroundService）：
        // StartAsync 同步抛出会经 Host.StartAsync（默认串行启动、首个异常原样重抛）
        // 中止宿主启动，异常不会被注册容错吞掉。

        /// <summary>违规测试任务：声明了一个收窄队列集合外的队列</summary>
        [RecurringJob("*/1 * * * *", RecurringJobId = "queue-validation:violating", Queue = "not-served-queue")]
        private sealed class ViolatingJob : IRecurringJob
        {
            public void Execute(PerformContext context) { }
        }

        /// <summary>合规测试任务：队列在收窄集合内</summary>
        [RecurringJob("*/1 * * * *", RecurringJobId = "queue-validation:served", Queue = "default")]
        private sealed class ServedJob : IRecurringJob
        {
            public void Execute(PerformContext context) { }
        }

        /// <summary>构造被测 JobsService（Hangfire 客户端/管理器用最小替身）</summary>
        private static (JobsService Service, StubRecurringJobManager Manager) BuildJobsService(IEnumerable<IRecurringJob> jobs, HangfireOptions options)
        {
            var manager = new StubRecurringJobManager();

            var service = new JobsService(
                new StubBackgroundJobClient(),
                manager,
                NullLogger<JobsService>.Instance,
                jobs,
                Options.Create(options));

            return (service, manager);
        }

        [Fact]
        public async Task StartAsync_Throws_InvalidOperationException_When_Violating_Job_Registered()
        {
            // 校验违规必须从 StartAsync 同步抛出（Host.StartAsync 原样重抛中止宿主启动），
            // 而不是被注册阶段的 try/catch 吞掉只记日志；且校验先于注册——
            // 抛出时不能已经向 Hangfire 写入过任何定时任务
            var (service, manager) = BuildJobsService(
                new IRecurringJob[] { new ViolatingJob() },
                new HangfireOptions { EnableServer = true, Queues = new List<string> { "default" } });

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.StartAsync(CancellationToken.None));

            Assert.Equal(0, manager.AddOrUpdateCalls);
            Assert.Equal(0, manager.RemoveIfExistsCalls);
        }

        [Fact]
        public async Task StartAsync_Registers_Jobs_When_All_Queues_Served()
        {
            // 合规路径：StartAsync 正常完成，且注册确实发生（AddOrUpdate 被调用一次）
            var (service, manager) = BuildJobsService(
                new IRecurringJob[] { new ServedJob() },
                new HangfireOptions { EnableServer = true, Queues = new List<string> { "default" } });

            await service.StartAsync(CancellationToken.None);

            Assert.Equal(1, manager.AddOrUpdateCalls);
            Assert.Equal(0, manager.RemoveIfExistsCalls);
        }

        [Fact]
        public async Task StartAsync_Skips_Queue_Validation_When_Server_Disabled()
        {
            // EnableServer = false 的宿主不消费任何队列，Queues 对它没有意义——
            // 跳过校验（违规任务不使启动失败），但注册仍照常执行
            var (service, manager) = BuildJobsService(
                new IRecurringJob[] { new ViolatingJob() },
                new HangfireOptions { EnableServer = false, Queues = new List<string> { "default" } });

            await service.StartAsync(CancellationToken.None);

            Assert.Equal(1, manager.AddOrUpdateCalls);
        }

        private sealed class StubBackgroundJobClient : IBackgroundJobClient
        {
            public string Create(Job job, IState state) => "stub-job-id";

            public bool ChangeState(string jobId, IState state, string expectedState) => false;
        }

        private sealed class StubRecurringJobManager : IRecurringJobManager
        {
            // JobsService 调用的 (id, job, cron, timeZone, queue) 五参形式是扩展方法，接口本体为此四参
            public int AddOrUpdateCalls { get; private set; }

            public int RemoveIfExistsCalls { get; private set; }

            public void AddOrUpdate(string recurringJobId, Job job, string cronExpression, RecurringJobOptions options)
                => AddOrUpdateCalls++;

            public void RemoveIfExists(string recurringJobId)
                => RemoveIfExistsCalls++;

            public void Trigger(string recurringJobId) { }
        }
    }
}
