using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Hangfire;
using Hangfire.Common;
using Hangfire.Server;
using Hangfire.Storage;

using Leelite.Framework.EntityFramework.Domain.Outbox;

using Xunit;

namespace Leelite.Framework.XUnitTest
{
    /// <summary>
    /// OutboxDispatchJob 令牌透传（F2 规格 4）：Hangfire 执行作业时给
    /// Execute(PerformContext) 注入的 context.CancellationToken 是
    /// IJobCancellationToken（服务器停机 + 作业中止的链接令牌），真令牌是它的
    /// ShutdownToken。用 PerformContext 公开构造函数 + 替身 IJobCancellationToken
    /// （返回已取消令牌）验证：Execute 把 ShutdownToken 传给投递器、取消以
    /// OperationCanceledException 冒出——投递器替身在方法内
    /// ThrowIfCancellationRequested（真实现批取前的同语义行为），若 Execute 传
    /// None/缺省令牌则替身不抛，测试失败；若取的不是 ShutdownToken 则捕获断言失败。
    /// </summary>
    public class OutboxDispatchJobTokenTests
    {
        /// <summary>已取消令牌替身（模拟 Hangfire 停机注入）。</summary>
        private sealed class CancelledJobToken : IJobCancellationToken
        {
            private readonly CancellationToken _token;

            public CancelledJobToken(CancellationToken token)
            {
                _token = token;
            }

            public CancellationToken ShutdownToken => _token;

            public void ThrowIfCancellationRequested() => _token.ThrowIfCancellationRequested();
        }

        /// <summary>
        /// 存储连接替身：PerformContext 构造对 null connection 抛
        /// ArgumentNullException，须给真实实例；本路径不触达存储，全部成员
        /// NotSupportedException（不可静默吞错）。成员清单按 Hangfire.Core
        /// 1.8.25 的 IStorageConnection（ilspycmd 反编译核对）。
        /// </summary>
        private sealed class NotSupportedStorageConnection : IStorageConnection
        {
            public IWriteOnlyTransaction CreateWriteTransaction() => throw new NotSupportedException();

            public IDisposable AcquireDistributedLock(string resource, TimeSpan timeout) => throw new NotSupportedException();

            public string CreateExpiredJob(Job job, IDictionary<string, string> parameters, DateTime createdAt, TimeSpan expireIn) => throw new NotSupportedException();

            public IFetchedJob FetchNextJob(string[] queues, CancellationToken cancellationToken) => throw new NotSupportedException();

            public void SetJobParameter(string id, string name, string value) => throw new NotSupportedException();

            public string GetJobParameter(string id, string name) => throw new NotSupportedException();

            public JobData GetJobData(string jobId) => throw new NotSupportedException();

            public StateData GetStateData(string jobId) => throw new NotSupportedException();

            public void AnnounceServer(string serverId, ServerContext context) => throw new NotSupportedException();

            public void RemoveServer(string serverId) => throw new NotSupportedException();

            public void Heartbeat(string serverId) => throw new NotSupportedException();

            public int RemoveTimedOutServers(TimeSpan timeOut) => throw new NotSupportedException();

            public HashSet<string> GetAllItemsFromSet(string key) => throw new NotSupportedException();

            public string GetFirstByLowestScoreFromSet(string key, double fromScore, double toScore) => throw new NotSupportedException();

            public void SetRangeInHash(string key, IEnumerable<KeyValuePair<string, string>> keyValuePairs) => throw new NotSupportedException();

            public Dictionary<string, string> GetAllEntriesFromHash(string key) => throw new NotSupportedException();

            public void Dispose() { }
        }

        /// <summary>投递器替身：记录收到的令牌并按其取消状态抛出。</summary>
        private sealed class RecordingDispatcher : IOutboxDispatcher
        {
            public CancellationToken ReceivedToken = CancellationToken.None;

            public Task EnqueueAsync(object @event, string error) => throw new NotSupportedException();

            public Task<int> DispatchPendingAsync(int maxTryCount = 10, int batchSize = 100, CancellationToken cancellationToken = default)
            {
                ReceivedToken = cancellationToken;
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(0);
            }
        }

        [Fact]
        public void OutboxDispatchJob_透传停机令牌_预取消时抛出取消异常()
        {
            var cts = new CancellationTokenSource();
            cts.Cancel();

            var dispatcher = new RecordingDispatcher();
            // PerformContext 公开构造（连接给 NotSupported 替身、作业记录给最小
            // 真实实例——构造对两者 null 均抛 ArgumentNullException；本路径其余
            // 成员不触达）
            var context = new PerformContext(
                null,
                new NotSupportedStorageConnection(),
                // 完全限定：本命名空间外层有 Leelite.Framework.BackgroundJob
                // 命名空间，裸 BackgroundJob 会被解析成命名空间（CS0118）
                new Hangfire.BackgroundJob("test-job", null, DateTime.UtcNow),
                new CancelledJobToken(cts.Token));

            var job = new OutboxDispatchJob(dispatcher);

            Assert.Throws<OperationCanceledException>(() => job.Execute(context));

            Assert.True(dispatcher.ReceivedToken.IsCancellationRequested);
        }
    }
}
