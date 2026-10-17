using System;
using System.Security.Claims;
using System.Threading.Tasks;

using Leelite.Modules.Identity.Models.UserAgg;

using Microsoft.AspNetCore;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Leelite.Modules.IdentityServer.STS
{
    /// <summary>
    /// 授权码端点：验证登录后签发授权码（PKCE 由 OpenIddict 校验，code 兑换自动处理）。
    /// </summary>
    public class AuthorizeController : Controller
    {
        private readonly UserManager<User> _userManager;

        public AuthorizeController(UserManager<User> userManager)
        {
            _userManager = userManager;
        }

        [HttpGet("~/connect/authorize")]
        [HttpPost("~/connect/authorize")]
        public async Task<IActionResult> Authorize()
        {
            var request = HttpContext.GetOpenIddictServerRequest()
                ?? throw new InvalidOperationException("无法解析 OpenIddict 请求");

            // 未登录则跳转登录页（Identity.UI 模块提供），登录后回跳本端点
            var result = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
            if (result is not { Succeeded: true } || result.Principal is null)
            {
                return Challenge(
                    authenticationSchemes: new[] { IdentityConstants.ApplicationScheme },
                    properties: new AuthenticationProperties { RedirectUri = HttpContext.Request.PathBase + HttpContext.Request.Path + HttpContext.Request.QueryString });
            }

            var user = await _userManager.GetUserAsync(result.Principal);
            if (user is null)
            {
                return Challenge(authenticationSchemes: new[] { IdentityConstants.ApplicationScheme });
            }

            var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);

            identity.SetClaim(Claims.Subject, await _userManager.GetUserIdAsync(user));
            identity.SetClaim(Claims.Name, await _userManager.GetUserNameAsync(user));
            identity.SetScopes(request.GetScopes());
            identity.SetResources(request.GetScopes());

            return SignIn(new ClaimsPrincipal(identity), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }
    }
}
