using Leelite.Framework.Service;
using Leelite.Modules.MultiTenant.Dtos.TenantUserDtos;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

namespace Leelite.Modules.MultiTenant.Interfaces
{
    public interface ITenantUserService : ICrudService<Models.TenantUserAgg.TenantUser, long, TenantUserDto, TenantUserCreateRequest, TenantUserUpdateRequest, TenantUserQueryParameter>
    {
    }
}
