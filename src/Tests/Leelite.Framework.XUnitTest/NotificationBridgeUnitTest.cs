using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Framework.Data.Query;
using Leelite.Framework.Data.Query.Paging;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Framework.Domain.Command;
using Leelite.Framework.Domain.Event;
using Leelite.Framework.Domain.Repository;
using Leelite.Framework.Domain.UnitOfWork;
using Leelite.Framework.Service.Commands;
using Leelite.Modules.MessageCenter.Contexts;
using Leelite.Modules.MessageCenter.Dtos.MessageDtos;
using Leelite.Modules.MessageCenter.Models.MessageAgg;
using Leelite.Modules.MessageCenter.Models.MessageTypeAgg;
using Leelite.Modules.MessageCenter.Notifications;
using Leelite.Modules.MessageCenter.Repositories;

using Xunit;

namespace Leelite.Framework.XUnitTest
{
    /// <summary>
    /// 通知桥接验证：实现 INotificationEvent 的领域事件被转换为站内消息创建命令，
    /// 并按消息类型 ValidDays 计算 ExpirationTime（防删除 Job 误清）。
    /// </summary>
    public class NotificationBridgeUnitTest
    {
        public class OrderShippedNotification : IDomainEvent, INotificationEvent
        {
            public Guid Id { get; set; }
            public DateTime EventTime { get; set; }
            public long UserId { get; set; }
            public int MessageTypeId { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
        }

        private class SpyCommandBus : ICommandBus
        {
            public object LastCommand;

            public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default)
            {
                LastCommand = command;
                return Task.FromResult(default(TResult));
            }
        }

        /// <summary>内存版消息类型仓储替身：仅 Find 走内存过滤，其余成员测试不触达。</summary>
        private class SpyMessageTypeRepository : IMessageTypeRepository
        {
            public IList<MessageType> Types { get; } = new List<MessageType>();

            public IList<MessageType> Find(Expression<Func<MessageType, bool>> predicate = null)
            {
                var query = Types.AsQueryable();
                return predicate != null ? query.Where(predicate).ToList() : query.ToList();
            }

            public IQueryable<MessageType> AsQueryable(Expression<Func<MessageType, bool>> predicate = null)
                => predicate != null ? Types.AsQueryable().Where(predicate) : Types.AsQueryable();

            public void AsNoTracking() { }
            public void AsTracking() { }
            public int Count(Expression<Func<MessageType, bool>> predicate = null) => Find(predicate).Count;
            public Task<int> CountAsync(Expression<Func<MessageType, bool>> predicate = null, CancellationToken cancellationToken = default) => Task.FromResult(Count(predicate));
            public bool Exists(Expression<Func<MessageType, bool>> predicate = null) => Find(predicate).Any();
            public Task<bool> ExistsAsync(Expression<Func<MessageType, bool>> predicate = null, CancellationToken cancellationToken = default) => Task.FromResult(Exists(predicate));
            public IList<MessageType> Find<TQueryParameter>(IGenericQuery<MessageType, TQueryParameter> query) where TQueryParameter : GenericParameter<MessageType> => Find();
            public IList<MessageType> FindPage<TQueryParameter>(IPagingQuery<MessageType, TQueryParameter> query) where TQueryParameter : PageParameter<MessageType> => Find();
            public PageList<MessageType> FindPageList<TQueryParameter>(IPagingQuery<MessageType, TQueryParameter> query) where TQueryParameter : PageParameter<MessageType> => new PageList<MessageType>();
            public Task<IList<MessageType>> FindAsync<TQueryParameter>(IGenericQuery<MessageType, TQueryParameter> query, CancellationToken cancellationToken = default) where TQueryParameter : GenericParameter<MessageType> => Task.FromResult(Find());
            public Task<IList<MessageType>> FindAsync(Expression<Func<MessageType, bool>> predicate = null, CancellationToken cancellationToken = default) => Task.FromResult(Find(predicate));
            public Task<IList<MessageType>> FindPageAsync<TQueryParameter>(IPagingQuery<MessageType, TQueryParameter> query, CancellationToken cancellationToken = default) where TQueryParameter : PageParameter<MessageType> => Task.FromResult(Find());
            public Task<PageList<MessageType>> FindPageListAsync<TQueryParameter>(IPagingQuery<MessageType, TQueryParameter> query, CancellationToken cancellationToken = default) where TQueryParameter : PageParameter<MessageType> => Task.FromResult(new PageList<MessageType>());
            public void Add(MessageType entity) { }
            public void AddRange(IEnumerable<MessageType> entities) { }
            public Task AddAsync(MessageType entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task AddRangeAsync(IEnumerable<MessageType> entities, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public void Remove(MessageType entity) { }
            public void RemoveRange(IEnumerable<MessageType> entities) { }
            public Task RemoveAsync(MessageType entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task RemoveRangeAsync(IEnumerable<MessageType> entities, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public void Update(MessageType entity) { }
            public void UpdateRange(IEnumerable<MessageType> entities) { }
            public Task UpdateAsync(MessageType entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task UpdateRangeAsync(IEnumerable<MessageType> entities, CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        [Fact]
        public async Task 通知事件转换为消息创建命令并按ValidDays计算过期时间()
        {
            var spy = new SpyCommandBus();
            var repository = new SpyMessageTypeRepository();
            repository.Types.Add(new MessageType { Id = 3, ValidDays = 7 });
            var handler = new NotificationEventHandler<OrderShippedNotification>(spy, repository);

            await handler.Handle(new OrderShippedNotification
            {
                UserId = 42,
                MessageTypeId = 3,
                Title = "订单已发货",
                Description = "您的订单 SO-001 已发货",
            }, CancellationToken.None);

            var command = Assert.IsType<CreateCommand<MessageCreateRequest, MessageDto, Message, long>>(spy.LastCommand);

            Assert.Equal(42, command.Source.UserId);
            Assert.Equal(3, command.Source.MessageTypeId);
            Assert.Equal("订单已发货", command.Source.Title);
            Assert.Equal("您的订单 SO-001 已发货", command.Source.Description);

            // ValidDays 生效：ExpirationTime = CreateTime + 7 天（容忍断言耗时误差）
            Assert.True(command.Source.CreateTime > DateTime.UtcNow.AddSeconds(-5));
            Assert.True(command.Source.ExpirationTime > DateTime.UtcNow.AddDays(6.99));
            Assert.True(command.Source.ExpirationTime <= DateTime.UtcNow.AddDays(7.01));
        }

        [Fact]
        public async Task 消息类型缺失时保持默认过期时间()
        {
            var spy = new SpyCommandBus();
            var repository = new SpyMessageTypeRepository();
            var handler = new NotificationEventHandler<OrderShippedNotification>(spy, repository);

            await handler.Handle(new OrderShippedNotification
            {
                UserId = 42,
                MessageTypeId = 99,
                Title = "订单已发货",
                Description = "您的订单 SO-001 已发货",
            }, CancellationToken.None);

            var command = Assert.IsType<CreateCommand<MessageCreateRequest, MessageDto, Message, long>>(spy.LastCommand);

            Assert.Equal(default, command.Source.ExpirationTime);
        }
    }
}
