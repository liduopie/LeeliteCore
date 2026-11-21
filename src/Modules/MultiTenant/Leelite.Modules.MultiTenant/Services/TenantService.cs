using System;
using System.Threading.Tasks;

using Leelite.Framework.Domain.Command;
using Leelite.Framework.Service;
using Leelite.Modules.MultiTenant.Dtos.TenantDtos;
using Leelite.Modules.MultiTenant.Interfaces;
using Leelite.Modules.MultiTenant.Models.TenantAgg;
using Leelite.Modules.MultiTenant.Repositories;

using Microsoft.Extensions.Logging;

namespace Leelite.Modules.MultiTenant.Services
{
    public class TenantService : CrudService<Tenant, string, TenantDto, TenantCreateRequest, TenantUpdateRequest, TenantQueryParameter>, ITenantService
    {
        public TenantService(
            ITenantRepository repository,
            ICommandBus commandBus,
            ILogger<TenantService> logger
            ) : base(repository, commandBus, logger)
        {
        }

        public override async Task<TenantDto> CreateAsync(TenantCreateRequest request)
        {
            // Id 留空时自动生成 Guid（业务亦可显式指定）
            if (string.IsNullOrEmpty(request.Id))
            {
                request.Id = Guid.NewGuid().ToString();
            }

            return await base.CreateAsync(request);
        }
    }
}
