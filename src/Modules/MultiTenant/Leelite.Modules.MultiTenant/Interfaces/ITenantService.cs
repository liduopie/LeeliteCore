using System.Threading.Tasks;

using Leelite.Framework.Service;
using Leelite.Modules.MultiTenant.Dtos.TenantDtos;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

namespace Leelite.Modules.MultiTenant.Interfaces
{
    public interface ITenantService : ICrudService<Tenant, string, TenantDto, TenantCreateRequest, TenantUpdateRequest, TenantQueryParameter>
    {
        /// <summary>重新生成 ApiKey（只存哈希），明文仅本次返回一次</summary>
        Task<string> RegenerateApiKeyAsync(string id);
    }
}
