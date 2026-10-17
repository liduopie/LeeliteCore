using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace Leelite.Modules.IdentityServer.STS
{
    /// <summary>
    /// SPA 客户端参数端点（供 Angular oidc-client 拉取连接参数），
    /// 取代原 ApiAuthorization.IdentityServer 的 IClientRequestParametersProvider。
    /// 数据来自配置节 IdentityServer:Clients:{clientId}。
    /// </summary>
    public class OidcConfigurationController : ControllerBase
    {
        private readonly IConfiguration _configuration;

        public OidcConfigurationController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        [HttpGet("_configuration/{clientId}")]
        public IActionResult GetClientRequestParameters(string clientId)
        {
            var section = _configuration.GetSection($"IdentityServer:Clients:{clientId}");
            if (!section.Exists())
            {
                return NotFound();
            }

            var authority = _configuration["IdentityServer:Authority"]
                ?? $"{Request.Scheme}://{Request.Host}";

            return Ok(new
            {
                authority,
                client_id = clientId,
                redirect_uri = section["RedirectUri"],
                post_logout_redirect_uri = section["PostLogoutRedirectUri"],
                response_type = section["ResponseType"] ?? "code",
                scope = section["Scope"] ?? "openid profile",
            });
        }
    }
}
