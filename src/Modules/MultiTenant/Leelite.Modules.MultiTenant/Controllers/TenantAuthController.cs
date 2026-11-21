using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

using Leelite.Modules.MultiTenant.Authentication;
using Leelite.Modules.MultiTenant.Dtos.TenantUserDtos;
using Leelite.Modules.MultiTenant.Services;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leelite.Modules.MultiTenant.WebApi
{
    /// <summary>
    /// 租户用户认证端点（C 端）：登录签发 JWT。与 Identity 管理端认证
    /// （cookie/OpenIddict）互不影响——JwtBearer 为命名方案，仅本控制器显式使用。
    /// </summary>
    [ApiController]
    [Area("MultiTenant")]
    [Route("api/[area]/auth")]
    public class TenantAuthController : ControllerBase
    {
        private readonly ITenantAuthService _authService;

        public TenantAuthController(ITenantAuthService authService)
        {
            _authService = authService;
        }

        /// <summary>
        /// 用户名密码登录。租户由请求解析管线确定（X-Tenant-Id/X-Api-Key）；
        /// 签发的令牌内含 tenant_id 声明，后续请求免带租户头。
        /// </summary>
        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<ActionResult<TenantTokenDto>> Login([FromBody] TenantLoginRequest request)
        {
            try
            {
                var token = await _authService.LoginAsync(request);
                return Ok(token);
            }
            catch (UnauthorizedAccessException)
            {
                return Unauthorized();
            }
        }

        /// <summary>
        /// 当前令牌用户信息（uid 声明取用户，租户过滤自动生效）。
        /// </summary>
        [HttpGet("me")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<ActionResult<TenantUserDto>> Me()
        {
            var uidClaim = User.FindFirstValue("uid");
            if (!long.TryParse(uidClaim, out var uid))
                return Unauthorized();

            var user = await _authService.GetCurrentUserAsync(uid);
            if (user == null)
                return NotFound();

            return Ok(user);
        }
    }
}
