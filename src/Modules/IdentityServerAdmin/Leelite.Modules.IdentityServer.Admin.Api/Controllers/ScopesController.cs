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
    /// OpenIddict 作用域管理 API —— 管理面动作，收口为 Admin 策略。
    /// </summary>
    [ApiController]
    [Route("api/oidc/scopes")]
    [Authorize(Policy = LeeliteAuthorizationDefaults.AdminPolicy, AuthenticationSchemes = LeeliteAuthorizationDefaults.AdminSchemes)]
    public class ScopesController : ControllerBase
    {
        private readonly IOpenIddictScopeService _service;

        public ScopesController(IOpenIddictScopeService service)
        {
            _service = service;
        }

        [HttpGet]
        public Task<IList<ScopeDto>> GetListAsync() => _service.GetListAsync();

        [HttpGet("{name}")]
        public async Task<IActionResult> GetAsync(string name)
        {
            var dto = await _service.GetAsync(name);
            if (dto is null) return NotFound();
            return Ok(dto);
        }

        [HttpPost]
        public Task CreateAsync([FromBody] ScopeDto dto) => _service.CreateAsync(dto);

        [HttpPut("{name}")]
        public Task UpdateAsync(string name, [FromBody] ScopeDto dto) => _service.UpdateAsync(name, dto);

        [HttpDelete("{name}")]
        public Task DeleteAsync(string name) => _service.DeleteAsync(name);
    }
}
