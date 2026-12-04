using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Core.Messaging;

using Microsoft.EntityFrameworkCore;

namespace Leelite.Framework.EntityFramework.Domain.Outbox
{
    /// <summary>
    /// 事件发件箱投递器：重投分发失败的事件（由后台任务周期调用，独立可测）。
    /// </summary>
    public interface IOutboxDispatcher
    {
        /// <summary>
        /// 落库一条待重试事件（工作单元分发失败时调用）。
        /// </summary>
        Task EnqueueAsync(object @event, string error);

        /// <summary>
        /// 扫描未成功投递的事件并重试：成功移除、失败累计次数并记录原因。
        /// 传入的服务器停机令牌（Hangfire 侧触发）在批取前检查——取消时整轮退出、
        /// 零投递；批内处理不响应取消。
        /// </summary>
        /// <returns>本次成功投递条数</returns>
        Task<int> DispatchPendingAsync(int maxTryCount = 10, int batchSize = 100, CancellationToken cancellationToken = default);
    }

    public class OutboxDispatcher : IOutboxDispatcher
    {
        private static readonly JsonSerializerOptions _serializerOptions = new()
        {
            WriteIndented = false,
        };

        private readonly OutboxContext _context;
        private readonly IMessageDispatcher _dispatcher;

        public OutboxDispatcher(OutboxContext context, IMessageDispatcher dispatcher)
        {
            _context = context;
            _dispatcher = dispatcher;
        }

        public async Task EnqueueAsync(object @event, string error)
        {
            if (@event is null) return;

            _context.EventOutbox.Add(new EventOutbox
            {
                Id = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                EventType = @event.GetType().AssemblyQualifiedName,
                Payload = JsonSerializer.Serialize(@event, @event.GetType(), _serializerOptions),
                CreatedAt = DateTime.UtcNow,
                TryCount = 0,
                LastError = error,
            });

            await _context.SaveChangesAsync();
        }

        public async Task<int> DispatchPendingAsync(int maxTryCount = 10, int batchSize = 100, CancellationToken cancellationToken = default)
        {
            // 批取前检查一次取消（F2）：定时任务把服务器停机令牌传进来，停机/
            // 作业中止时整轮退出、零投递；显式检查同时让 InMemory 这类不响应
            // 异步取消的 provider（测试环境）与真实 provider 语义一致。
            // 循环内不检查取消——一批最多 batchSize 条、处理很快，中途退出会让
            // 已投递成功的条目来不及保存而被重复投递；SaveChangesAsync 也不传
            // 令牌（写序列中途取消会留半完成状态）。
            cancellationToken.ThrowIfCancellationRequested();

            var pending = await _context.EventOutbox
                .Where(e => e.TryCount < maxTryCount)
                .OrderBy(e => e.CreatedAt)
                .Take(batchSize)
                .ToListAsync(cancellationToken);

            var dispatched = 0;

            foreach (var entry in pending)
            {
                entry.TryCount++;
                entry.LastTryAt = DateTime.UtcNow;

                try
                {
                    var eventType = Type.GetType(entry.EventType)
                        ?? throw new InvalidOperationException($"无法解析事件类型：{entry.EventType}");

                    var @event = JsonSerializer.Deserialize(entry.Payload, eventType, _serializerOptions);

                    await _dispatcher.Publish(@event!);

                    // 投递成功移除记录
                    _context.EventOutbox.Remove(entry);
                    dispatched++;
                }
                catch (Exception ex)
                {
                    entry.LastError = ex.Message;
                }
            }

            await _context.SaveChangesAsync();

            return dispatched;
        }
    }
}
