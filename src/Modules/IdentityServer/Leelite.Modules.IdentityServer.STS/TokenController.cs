using System;
using System.Security.Claims;
using System.Threading.Tasks;

using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Leelite.Modules.IdentityServer.STS
{
    /// <summary>
    /// 令牌端点：授权码兑换由 OpenIddict 自动处理，此处仅处理客户端凭证流。
    /// </summary>
    [AllowAnonymous]
    public class TokenController : Controller
    {
        [HttpPost("~/connect/token")]
        public Task<IActionResult> Exchange()
        {
            var request = HttpContext.GetOpenIddictServerRequest()
                ?? throw new InvalidOperationException("无法解析 OpenIddict 请求");

            if (request.IsClientCredentialsGrantType())
            {
                var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
                identity.SetClaim(Claims.Subject, request.ClientId ?? "client");
                return Task.FromResult<IActionResult>(SignIn(
                    new ClaimsPrincipal(identity),
                    OpenIddictServerAspNetCoreDefaults.AuthenticationScheme));
            }

            // 授权码流（含 PKCE）与其它流由 OpenIddict 内建处理
            throw new NotImplementedException("不支持的授权类型: " + request.GrantType);
        }
    }
}
