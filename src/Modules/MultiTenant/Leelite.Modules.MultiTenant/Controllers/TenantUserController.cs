using System.Threading.Tasks;

using Leelite.Framework.WebApi;
using Leelite.Modules.MultiTenant.Dtos.TenantUserDtos;
using Leelite.Modules.MultiTenant.Interfaces;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

using Microsoft.AspNetCore.Mvc;

namespace Leelite.Modules.MultiTenant.WebApi
{
    /// <summary>
    /// 租户用户管理 API。查询/变更自动按当前解析租户隔离
    /// （解析源：X-Api-Key / X-Tenant-Id 头 / tenant_id 声明）。
    /// </summary>
    [ApiController]
    [Area("MultiTenant")]
    [Route("api/[area]/[controller]")]
    public class TenantUserController : RESTfulController<TenantUser, long, TenantUserDto, TenantUserCreateRequest, TenantUserUpdateRequest, TenantUserQueryParameter>
    {
        private readonly ITenantUserService _service;

        public TenantUserController(ITenantUserService service) : base(service)
        {
            _service = service;
        }
    }
}
