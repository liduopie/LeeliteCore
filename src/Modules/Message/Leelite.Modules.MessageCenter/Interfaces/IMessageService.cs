using Leelite.Framework.Service;
using Leelite.Modules.MessageCenter.Dtos.MessageDtos;
using Leelite.Modules.MessageCenter.Models.MessageAgg;

using System.Threading.Tasks;

namespace Leelite.Modules.MessageCenter.Interfaces
{
    public interface IMessageService : ICrudService<Message, long, MessageDto, MessageCreateRequest, MessageUpdateRequest, MessageQueryParameter>
    {
        /// <summary>
        /// 标记当前用户的一条消息为已读（仓储侧归属校验，非本人消息返回 false）。
        /// </summary>
        Task<bool> MarkReadAsync(long id, long userId);
    }
}
