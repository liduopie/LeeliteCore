using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Leelite.AspNetCore.Authorization;
using Leelite.Modules.IdentityServer.Admin.Dtos;
using Leelite.Modules.IdentityServer.Admin.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leelite.Modules.IdentityServer.Admin.Api.Controllers
{
    /// <summary>
    /// OpenIddict 客户端管理 API —— 管理面动作，收口为 Admin 策略。
    /// </summary>
    [ApiController]
    [Route("api/oidc/applications")]
    [Authorize(Policy = LeeliteAuthorizationDefaults.AdminPolicy, AuthenticationSchemes = LeeliteAuthorizationDefaults.AdminSchemes)]
    public class ApplicationsController : ControllerBase
    {
        private readonly IOpenIddictApplicationService _service;

        public ApplicationsController(IOpenIddictApplicationService service)
        {
            _service = service;
        }

        [HttpGet]
        public Task<IList<ApplicationDto>> GetListAsync() => _service.GetListAsync();

        [HttpGet("{clientId}")]
        public async Task<IActionResult> GetAsync(string clientId)
        {
            var dto = await _service.GetAsync(clientId);
            if (dto is null) return NotFound();
            return Ok(dto);
        }

        [HttpPost]
        public async Task<IActionResult> CreateAsync([FromBody] ApplicationDto dto)
        {
            await _service.CreateAsync(dto);
            // 不用 CreatedAtAction：Async 后缀被路由裁剪后 action 名不匹配会抛
            // "No route matches the supplied values"，直接拼 Location 更稳
            return Created($"/api/oidc/applications/{Uri.EscapeDataString(dto.ClientId)}", dto);
        }

        [HttpPut("{clientId}")]
        public Task UpdateAsync(string clientId, [FromBody] ApplicationDto dto) => _service.UpdateAsync(clientId, dto);

        [HttpDelete("{clientId}")]
        public Task DeleteAsync(string clientId) => _service.DeleteAsync(clientId);
    }
}
