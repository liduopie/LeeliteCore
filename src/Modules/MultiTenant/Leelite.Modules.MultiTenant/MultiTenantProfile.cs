using AutoMapper;

using Leelite.Modules.MultiTenant.Dtos.TenantDtos;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

namespace Leelite.Modules.MultiTenant
{
    public class MultiTenantProfile : Profile
    {
        public MultiTenantProfile()
        {
            CreateMap<Tenant, TenantDto>();
            CreateMap<TenantCreateRequest, Tenant>()
                .ForMember(d => d.IsEnabled, o => o.MapFrom(_ => true))
                .ForMember(d => d.ApiKey, o => o.Ignore());
            CreateMap<TenantUpdateRequest, Tenant>();
        }
    }
}
