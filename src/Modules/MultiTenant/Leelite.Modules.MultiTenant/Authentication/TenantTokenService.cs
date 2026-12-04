using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Leelite.Modules.MultiTenant.Authentication
{
    /// <summary>
    /// 租户用户 JWT 签发：轻量 access token（sub/uid/name/租户声明/user_type）。
    /// 租户声明（<see cref="TenantAuthDefaults.TenantClaimType"/>）填租户
    /// identifier（Tenant.Name，非主键 GUID）——与解析管线
    /// WithClaimStrategy(TenantAuthDefaults.TenantClaimType) 及
    /// Store.GetByIdentifierAsync 的语义对齐（声明策略产出 identifier，
    /// Store 按 identifier 定位租户）。登录后请求无需再携带租户头/ApiKey，
    /// 租户随令牌解析。
    /// </summary>
    public class TenantTokenService
    {
        private readonly TenantJwtOptions _options;

        public TenantTokenService(IOptions<TenantJwtOptions> options)
        {
            _options = options.Value;
        }

        public (string AccessToken, DateTime ExpiresAt) CreateAccessToken(TenantUser user, string tenantIdentifier)
        {
            var expires = DateTime.UtcNow.AddMinutes(_options.ExpireMinutes);

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim("uid", user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.UserName),
                new Claim(TenantAuthDefaults.TenantClaimType, tenantIdentifier),
                new Claim("user_type", user.UserType.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Secret));
            var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _options.Issuer,
                audience: _options.Audience,
                claims: claims,
                notBefore: DateTime.UtcNow,
                expires: expires,
                signingCredentials: credentials);

            return (new JwtSecurityTokenHandler().WriteToken(token), expires);
        }
    }
}
