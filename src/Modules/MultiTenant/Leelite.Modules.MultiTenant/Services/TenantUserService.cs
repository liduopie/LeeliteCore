using System;
using System.Security.Cryptography;
using System.Threading.Tasks;

using Leelite.Framework.Domain.Command;
using Leelite.Framework.Domain.UnitOfWork;
using Leelite.Framework.Service;
using Leelite.Framework.Service.Aspects;
using Leelite.Modules.MultiTenant.Dtos.TenantUserDtos;
using Leelite.Modules.MultiTenant.Interfaces;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;
using Leelite.Modules.MultiTenant.Repositories;

using Microsoft.Extensions.Logging;

namespace Leelite.Modules.MultiTenant.Services
{
    /// <summary>
    /// 租户用户服务。密码哈希用 PBKDF2（Rfc2898，SHA-256，10 万次迭代），
    /// 存储格式：iterations.hex-salt.hex-hash。
    /// </summary>
    public class TenantUserService : CrudService<TenantUser, long, TenantUserDto, TenantUserCreateRequest, TenantUserUpdateRequest, TenantUserQueryParameter>, ITenantUserService
    {
        private const int SaltSize = 16;
        private const int HashSize = 32;
        private const int Iterations = 100_000;

        public TenantUserService(
            ITenantUserRepository repository,
            ICommandBus commandBus,
            ILogger<TenantUserService> logger
            ) : base(repository, commandBus, logger)
        {
        }

        [UnitOfWork]
        public override async Task<TenantUserDto> CreateAsync(TenantUserCreateRequest request)
        {
            // 密码不进通用映射，单独哈希后写聚合；TenantId 由
            // MultiTenantContext 的写入强制管线按当前解析租户覆写
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var hash = Rfc2898DeriveBytes.Pbkdf2(request.Password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

            var entity = new TenantUser
            {
                UserName = request.UserName,
                PasswordHash = $"{Iterations}.{Convert.ToHexString(salt)}.{Convert.ToHexString(hash)}",
                UserType = request.UserType,
                NickName = request.NickName,
                Phone = request.Phone,
                Email = request.Email,
            };

            await Repository.AddAsync(entity);

            return MapTo<TenantUserDto>(entity);
        }
    }
}
