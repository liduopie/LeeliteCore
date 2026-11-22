using AutoMapper;

using Leelite.Modules.MultiTenant.Dtos.TenantDtos;
using Leelite.Modules.MultiTenant.Dtos.TenantUserDtos;
using Leelite.Modules.MultiTenant.Models.TenantAgg;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

namespace Leelite.Modules.MultiTenant
{
    public class MultiTenantProfile : Profile
    {
        public MultiTenantProfile()
        {
            CreateMap<Tenant, TenantDto>();
            CreateMap<TenantCreateRequest, Tenant>()
                .ForMember(d => d.IsEnabled, o => o.MapFrom(_ => true))
                .ForMember(d => d.ApiKeyHash, o => o.Ignore());
            CreateMap<TenantUpdateRequest, Tenant>();

            CreateMap<TenantUser, TenantUserDto>();
            CreateMap<TenantUserUpdateRequest, TenantUser>();
        }
    }
}
