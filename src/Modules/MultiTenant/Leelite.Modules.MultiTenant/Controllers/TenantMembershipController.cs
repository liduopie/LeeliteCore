using System.Threading.Tasks;

using Leelite.Framework.WebApi;
using Leelite.Modules.MultiTenant.Dtos.TenantMembershipDtos;
using Leelite.Modules.MultiTenant.Interfaces;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

using Microsoft.AspNetCore.Mvc;

namespace Leelite.Modules.MultiTenant.WebApi
{
    /// <summary>
    /// 租户会员资格管理 API（平台数据模型，全量可见；
    /// 租户侧读取自身资格时显式传 TenantId 查询参数）。
    /// </summary>
    [ApiController]
    [Area("MultiTenant")]
    [Route("api/[area]/[controller]")]
    public class TenantMembershipController : RESTfulController<TenantMembership, long, TenantMembershipDto, TenantMembershipCreateRequest, TenantMembershipUpdateRequest, TenantMembershipQueryParameter>
    {
        private readonly ITenantMembershipService _service;

        public TenantMembershipController(ITenantMembershipService service) : base(service)
        {
            _service = service;
        }
    }
}
