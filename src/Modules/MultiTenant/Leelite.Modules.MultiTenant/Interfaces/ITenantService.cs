using Leelite.Framework.Service;
using Leelite.Modules.MultiTenant.Dtos.TenantDtos;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

namespace Leelite.Modules.MultiTenant.Interfaces
{
    public interface ITenantService : ICrudService<Tenant, string, TenantDto, TenantCreateRequest, TenantUpdateRequest, TenantQueryParameter>
    {
    }
}
