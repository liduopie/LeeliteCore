using System.Threading.Tasks;

using Leelite.Framework.Domain.Command;
using Leelite.Framework.Domain.UnitOfWork;
using Leelite.Framework.Service;
using Leelite.Framework.Service.Aspects;
using Leelite.Modules.MultiTenant.Authentication;
using Leelite.Modules.MultiTenant.Dtos.TenantUserDtos;
using Leelite.Modules.MultiTenant.Interfaces;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;
using Leelite.Modules.MultiTenant.Repositories;

using Microsoft.Extensions.Logging;

namespace Leelite.Modules.MultiTenant.Services
{
    /// <summary>
    /// 租户用户服务。密码哈希格式见 TenantPasswordHasher（PBKDF2）。
    /// </summary>
    // 类级触发特性：使本类声明的 [UnitOfWork] 方法（CreateAsync override）真正被事务切面织入
    [ServiceAspects]
    public class TenantUserService : CrudService<TenantUser, long, TenantUserDto, TenantUserCreateRequest, TenantUserUpdateRequest, TenantUserQueryParameter>, ITenantUserService
    {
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
            // MultiTenantDbContext 的写入强制管线按当前解析租户覆写
            var entity = new TenantUser
            {
                UserName = request.UserName,
                PasswordHash = TenantPasswordHasher.Hash(request.Password),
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
