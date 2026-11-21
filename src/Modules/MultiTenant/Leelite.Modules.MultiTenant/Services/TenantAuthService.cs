using System;
using System.Linq;
using System.Threading.Tasks;

using Leelite.Commons.Lifetime;
using Leelite.Framework.Service;
using Leelite.Modules.MultiTenant.Authentication;
using Leelite.Modules.MultiTenant.Dtos.TenantUserDtos;
using Leelite.Modules.MultiTenant.Models.TenantAgg;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;
using Leelite.Modules.MultiTenant.Repositories;

using Microsoft.Extensions.Logging;

namespace Leelite.Modules.MultiTenant.Services
{
    /// <summary>
    /// 继承 IScope 纳入框架服务自动注册（与 ICrudService 链同机制）。
    /// </summary>
    public interface ITenantAuthService : IScope
    {
        Task<TenantTokenDto> LoginAsync(TenantLoginRequest request);
        Task<TenantUserDto?> GetCurrentUserAsync(long userId);
    }

    /// <summary>
    /// 租户用户认证：登录在当前解析租户内校验（查询过滤器天然隔离——
    /// 同名用户在不同租户互不可见），通过后签发带 tenant_id 声明的 JWT。
    /// </summary>
    public class TenantAuthService : AbstractService, ITenantAuthService
    {
        private readonly ITenantUserRepository _repository;
        private readonly ITenantRepository _tenantRepository;
        private readonly TenantTokenService _tokenService;

        public TenantAuthService(
            ITenantUserRepository repository,
            ITenantRepository tenantRepository,
            TenantTokenService tokenService,
            ILogger<TenantAuthService> logger
            ) : base(logger)
        {
            _repository = repository;
            _tenantRepository = tenantRepository;
            _tokenService = tokenService;
        }

        public async Task<TenantTokenDto> LoginAsync(TenantLoginRequest request)
        {
            var user = (await _repository.FindAsync(e => e.UserName == request.UserName)).FirstOrDefault();

            // 统一"用户不存在/密码错误/已禁用"拒绝语义，不泄露具体原因
            if (user == null
                || !TenantPasswordHasher.Verify(request.Password, user.PasswordHash)
                || !user.IsEnabled
                || user.IsDeleted)
            {
                throw new UnauthorizedAccessException("用户名或密码错误。");
            }

            user.LastLoginTime = DateTime.UtcNow;
            await _repository.UpdateAsync(user);

            // tenant_id 声明填租户 identifier（Tenant.Name）——声明策略按
            // identifier 定位租户（见 TenantTokenService 注释）
            var tenant = (await _tenantRepository.FindAsync(t => t.Id == user.TenantId)).FirstOrDefault();
            var tenantIdentifier = tenant?.Name ?? user.TenantId;

            var (accessToken, expiresAt) = _tokenService.CreateAccessToken(user, tenantIdentifier);

            return new TenantTokenDto
            {
                AccessToken = accessToken,
                ExpiresAt = expiresAt,
                ExpiresIn = (int)(expiresAt - DateTime.UtcNow).TotalSeconds,
                UserName = user.UserName,
                NickName = user.NickName,
                TenantId = user.TenantId,
                UserType = user.UserType,
            };
        }

        public async Task<TenantUserDto?> GetCurrentUserAsync(long userId)
        {
            var user = (await _repository.FindAsync(e => e.Id == userId)).FirstOrDefault();

            if (user == null)
                return null;

            return MapTo<TenantUserDto>(user);
        }
    }
}
