using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;

using Leelite.Modules.MultiTenant.BackgroundJobs;
using Leelite.Modules.MultiTenant.MultiTenant;

using Microsoft.Extensions.Logging;

using Xunit;

namespace Leelite.Framework.XUnitTest.MultiTenant
{
    /// <summary>
    /// TenantScopedRunner 逐租户编排单测（照 Hub PostAnalysisService /
    /// Inquiry PointsExpireService 现有逐租户循环的语义钉住）：
    /// ① 租户来源唯一——IMultiTenantStore&lt;TenantInfo&gt;.GetAllAsync()，
    ///    禁用/已删除租户由 store 层过滤（生产 MultiTenantStore.GetAllAsync
    ///    已内建 A3 过滤；假 store 持有三个租户、GetAllAsync 只吐两个启用的，
    ///    断言 action 永不见禁用租户）；
    /// ② 同 scope 写 TenantInfoHolder.Current 后执行 action（不新建作用域）；
    /// ③ 单租户异常 LogError 后继续，返回各租户结果之和。
    /// </summary>
    public class TenantScopedRunnerTests
    {
        /// <summary>假 store fixture：两个启用租户 + 一个禁用租户（All 含三个）</summary>
        private static FakeStore SeededStore()
        {
            var store = new FakeStore();
            store.All.Add(Info("tenant-a"));
            store.All.Add(Info("tenant-b"));
            store.All.Add(Info("disabled"));
            return store;
        }

        /// <summary>Finbuckle TenantInfo fixture（按 identifier 构造）</summary>
        private static TenantInfo Info(string identifier)
            => new TenantInfo { Id = identifier + "-id", Identifier = identifier, Name = identifier + "-title" };

        [Fact]
        public async Task RunAllTenants_Only_Sees_Store_GetAll_Output_Disabled_Tenant_Skipped()
        {
            // 断言两层：store 的 GetAllAsync 确实过滤了禁用租户（fixture 语义），
            // runner 逐租户动作只收到 GetAllAsync 输出——禁用租户永不进入 action
            var store = SeededStore();
            var holder = new TenantInfoHolder();
            var runner = new TenantScopedRunner(store, holder, new RecordingLogger());

            Assert.Equal(new[] { "tenant-a", "tenant-b" },
                (await store.GetAllAsync()).Select(t => t.Identifier));

            var seen = new List<string>();
            var total = await runner.RunAllTenantsAsync(ct =>
            {
                seen.Add(holder.Current?.Identifier!);
                return Task.FromResult(1);
            });

            Assert.Equal(new[] { "tenant-a", "tenant-b" }, seen);
            Assert.Equal(2, total);
        }

        [Fact]
        public async Task RunAllTenants_Writes_Holder_Per_Tenant_And_Restores_Original()
        {
            // action 执行时 holder.Current 已指向当前租户（同 scope 写入语义）；
            // 结束后恢复调用方原值（防租户残留泄漏——请求作用域内调用不得污染
            // 调用方的租户上下文）
            var store = SeededStore();
            var holder = new TenantInfoHolder();
            var runner = new TenantScopedRunner(store, holder, new RecordingLogger());

            var callerTenant = Info("caller-request");
            holder.Current = callerTenant;

            var snapshots = new List<string>();
            await runner.RunAllTenantsAsync(ct =>
            {
                snapshots.Add(holder.Current?.Id!);
                return Task.FromResult(0);
            });

            Assert.Equal(new[] { "tenant-a-id", "tenant-b-id" }, snapshots);
            Assert.Same(callerTenant, holder.Current);
        }

        [Fact]
        public async Task RunAllTenants_Sums_Per_Tenant_Results()
        {
            var runner = new TenantScopedRunner(SeededStore(), new TenantInfoHolder(), new RecordingLogger());

            var counter = 0;
            var total = await runner.RunAllTenantsAsync(_ =>
                Task.FromResult(++counter * 10));

            // 两个启用租户各执行一次：第一次返回 10、第二次返回 20，求和 30
            Assert.Equal(30, total);
        }

        [Fact]
        public async Task RunAllTenants_Continues_After_Tenant_Failure_And_Logs_Error()
        {
            var store = SeededStore();
            var holder = new TenantInfoHolder();
            var logger = new RecordingLogger();
            var runner = new TenantScopedRunner(store, holder, logger);

            var executed = new List<string>();
            var total = await runner.RunAllTenantsAsync(ct =>
            {
                var tenant = holder.Current?.Identifier!;
                if (tenant == "tenant-a")
                    throw new InvalidOperationException("tenant-boom");

                executed.Add(tenant);
                return Task.FromResult(7);
            });

            // 首租户失败不阻断：后续租户继续执行，总和只计成功的 7
            Assert.Equal(new[] { "tenant-b" }, executed);
            Assert.Equal(7, total);

            var error = Assert.Single(logger.Entries, e => e.Level == LogLevel.Error);
            Assert.Contains("tenant-a", error.Message);
        }

        [Fact]
        public async Task RunAllTenants_Propagates_OperationCanceledException_And_Restores_Holder()
        {
            // action 内抛 OCE 与循环头取消检查语义一致：原样冒出（不被
            // LogError-继续吞掉），且 holder 恢复调用方原值（finally 兜底）
            using var cts = new CancellationTokenSource();
            var store = SeededStore();
            var holder = new TenantInfoHolder();
            var runner = new TenantScopedRunner(store, holder, new RecordingLogger());

            var callerTenant = Info("caller-request");
            holder.Current = callerTenant;

            var executed = new List<string>();
            await Assert.ThrowsAsync<OperationCanceledException>(() =>
                runner.RunAllTenantsAsync(ct =>
                {
                    var tenant = holder.Current?.Identifier!;
                    executed.Add(tenant);
                    if (tenant == "tenant-a")
                        throw new OperationCanceledException(cts.Token);

                    return Task.FromResult(1);
                }, cts.Token));

            Assert.Equal(new[] { "tenant-a" }, executed); // 首租户 OCE 即中断，不继续
            Assert.Same(callerTenant, holder.Current);    // 异常逸出同样恢复原值
        }

        [Fact]
        public async Task RunAllTenants_Passes_CancellationToken_To_Action()
        {
            using var cts = new CancellationTokenSource();
            var runner = new TenantScopedRunner(SeededStore(), new TenantInfoHolder(), new RecordingLogger());

            var tokens = new List<bool>();
            await runner.RunAllTenantsAsync(ct =>
            {
                tokens.Add(ct.CanBeCanceled);
                return Task.FromResult(0);
            }, cts.Token);

            Assert.All(tokens, Assert.True);
            Assert.NotEmpty(tokens);
        }

        [Fact]
        public async Task RunAllTenants_With_Empty_Store_Returns_Zero()
        {
            var runner = new TenantScopedRunner(new FakeStore(), new TenantInfoHolder(), new RecordingLogger());

            var total = await runner.RunAllTenantsAsync(_ => Task.FromResult(1));

            Assert.Equal(0, total);
        }

        // 本段起启用 nullable 注释上下文（假 store 实现的接口签名带可空标注，
        // 参照 MultiTenantResolutionTests 的段式写法）
#nullable enable
        /// <summary>
        /// 模拟生产 MultiTenantStore 的假 store：内部登记三个租户
        /// （两个启用 + 一个禁用），GetAllAsync 按 A3 语义只返回启用的。
        /// </summary>
        private sealed class FakeStore : IMultiTenantStore<TenantInfo>
        {
            public readonly List<TenantInfo> All = new();

            /// <summary>GetAllAsync 输出（A3 过滤后的租户——fixture 里即启用的两个）</summary>
            public Task<IEnumerable<TenantInfo>> GetAllAsync()
                => Task.FromResult(All.Where(t => t.Identifier != "disabled").AsEnumerable());

            public Task<IEnumerable<TenantInfo>> GetAllAsync(int skip, int take)
                => Task.FromResult(All.Where(t => t.Identifier != "disabled").Skip(skip).Take(take));

            public Task<TenantInfo?> GetAsync(string id)
                => Task.FromResult(All.FirstOrDefault(t => t.Id == id && t.Identifier != "disabled"));

            public Task<TenantInfo?> GetByIdentifierAsync(string identifier)
                => Task.FromResult(All.FirstOrDefault(t => t.Identifier == identifier && identifier != "disabled"));

            public Task<bool> AddAsync(TenantInfo tenantInfo) => throw new NotSupportedException();
            public Task<bool> UpdateAsync(TenantInfo tenantInfo) => throw new NotSupportedException();
            public Task<bool> RemoveAsync(string identifier) => throw new NotSupportedException();
        }

        /// <summary>捕获级别与消息的测试 logger</summary>
        private sealed class RecordingLogger : ILogger<TenantScopedRunner>
        {
            public readonly List<(LogLevel Level, string Message)> Entries = new();

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => Entries.Add((logLevel, formatter(state, exception)));
        }
#nullable restore
    }
}
