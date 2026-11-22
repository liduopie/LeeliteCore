using System;
using System.Threading.Tasks;

using Leelite.Framework.WebApi;
using Leelite.Modules.MultiTenant.Dtos.TenantDtos;
using Leelite.Modules.MultiTenant.Interfaces;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

using Microsoft.AspNetCore.Mvc;

namespace Leelite.Modules.MultiTenant.WebApi
{
    /// <summary>
    /// 租户管理 API（平台级，非租户隔离数据）。
    /// </summary>
    [ApiController]
    [Area("MultiTenant")]
    [Route("api/[area]/[controller]")]
    public class TenantController : RESTfulController<Tenant, string, TenantDto, TenantCreateRequest, TenantUpdateRequest, TenantQueryParameter>
    {
        private readonly ITenantService _service;

        public TenantController(ITenantService service) : base(service)
        {
            _service = service;
        }

        /// <summary>
        /// 生成新的租户 ApiKey（旧 Key 立即失效；只存哈希，明文仅本次响应返回一次）
        /// </summary>
        [HttpPost("{id}/RegenerateApiKey")]
        public async Task<ActionResult<object>> RegenerateApiKey(string id)
        {
            var apiKey = await _service.RegenerateApiKeyAsync(id);
            return Ok(new { apiKey });
        }
    }
}
