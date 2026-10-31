using System;
using System.Security.Claims;
using System.Threading.Tasks;

using Leelite.Framework.Data.Query.OrderBy;
using Leelite.Framework.Data.Query.Paging;
using Leelite.Framework.WebApi;
using Leelite.Modules.MessageCenter.Dtos.MessageDtos;
using Leelite.Modules.MessageCenter.Interfaces;
using Leelite.Modules.MessageCenter.Models.MessageAgg;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leelite.Modules.MessageCenter.Models.MessageAgg.WebApi
{
    [ApiController]
    [Area("Message")]
    [Route("api/[area]/[controller]")]
    public class MessageController : RESTfulController<Message, long, MessageDto, MessageCreateRequest, MessageUpdateRequest, MessageQueryParameter>
    {
        private readonly IMessageService _service;

        public MessageController(IMessageService service) : base(service)
        {
            _service = service;
        }

        /// <summary>
        /// 当前用户的通知列表（服务端强制按登录用户过滤，不信任客户端 UserId）。
        /// </summary>
        [HttpGet("Mine")]
        [Authorize]
        public async Task<ActionResult<PageList<MessageDto>>> GetMine([FromQuery] MessageQueryParameter parameter)
        {
            parameter.UserId = CurrentUserId;
            parameter.Deleted = false;
            parameter.SortItems = new[] { new SortParam(nameof(Message.CreateTime), desc: true) };

            return await _service.GetPageListAsync(parameter);
        }

        /// <summary>
        /// 当前用户未读通知数。
        /// </summary>
        [HttpGet("MineUnreadCount")]
        [Authorize]
        public async Task<ActionResult<int>> GetMineUnreadCount()
        {
            var parameter = new MessageQueryParameter
            {
                UserId = CurrentUserId,
                ReadState = false,
                Deleted = false,
            };
            parameter.Pager.PageSize = 1;

            var page = await _service.GetPageListAsync(parameter);
            return Ok(page.TotalCount);
        }

        /// <summary>
        /// 标记当前用户的一条通知为已读（归属校验在仓储条件内，防越权改他人消息）。
        /// </summary>
        [HttpPost("MarkRead/{id}")]
        [Authorize]
        public async Task<IActionResult> MarkRead(long id)
        {
            var affected = await _service.MarkReadAsync(id, CurrentUserId);
            if (!affected)
            {
                return NotFound();
            }

            return Ok();
        }

        private long CurrentUserId =>
            long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    }
}
