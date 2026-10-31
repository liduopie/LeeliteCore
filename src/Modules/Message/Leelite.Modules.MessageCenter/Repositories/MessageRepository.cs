using System;
using System.Linq;
using System.Threading.Tasks;

using Leelite.Framework.Domain.Repository;
using Leelite.Framework.Domain.UnitOfWork;
using Leelite.Modules.MessageCenter.Contexts;
using Leelite.Modules.MessageCenter.Models.MessageAgg;

using Microsoft.EntityFrameworkCore;

namespace Leelite.Modules.MessageCenter.Repositories
{
    public interface IMessageRepository : IRepository<Message, long>
    {
        /// <summary>
        /// 标记用户的一条消息为已读（归属校验在条件内，非本人消息不生效）。
        /// ExecuteUpdate 单语句执行，不经变更跟踪与工作单元事务。
        /// </summary>
        Task<bool> MarkReadAsync(long id, long userId);
    }

    public class MessageRepository : EFRepository<Message, long>, IMessageRepository
    {
        public MessageRepository(MessageContext dbContext, IUnitOfWork unitOfWork) : base(dbContext, unitOfWork) { }

        public async Task<bool> MarkReadAsync(long id, long userId)
        {
            var affected = await DbSet
                .Where(m => m.Id == id && m.UserId == userId && !m.ReadState)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.ReadState, true)
                    .SetProperty(m => m.ReadTime, DateTime.UtcNow));

            return affected > 0;
        }
    }
}
