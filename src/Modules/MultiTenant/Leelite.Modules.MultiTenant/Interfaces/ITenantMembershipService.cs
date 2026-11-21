using Leelite.Framework.Service;
using Leelite.Modules.MultiTenant.Dtos.TenantMembershipDtos;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

namespace Leelite.Modules.MultiTenant.Interfaces
{
    public interface ITenantMembershipService : ICrudService<TenantMembership, long, TenantMembershipDto, TenantMembershipCreateRequest, TenantMembershipUpdateRequest, TenantMembershipQueryParameter>
    {
    }
}
