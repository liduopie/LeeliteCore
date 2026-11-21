using Leelite.Framework.Domain.Command;
using Leelite.Framework.Service;
using Leelite.Modules.MultiTenant.Dtos.TenantMembershipDtos;
using Leelite.Modules.MultiTenant.Interfaces;
using Leelite.Modules.MultiTenant.Models.TenantAgg;
using Leelite.Modules.MultiTenant.Repositories;

using Microsoft.Extensions.Logging;

namespace Leelite.Modules.MultiTenant.Services
{
    public class TenantMembershipService : CrudService<TenantMembership, long, TenantMembershipDto, TenantMembershipCreateRequest, TenantMembershipUpdateRequest, TenantMembershipQueryParameter>, ITenantMembershipService
    {
        public TenantMembershipService(
            ITenantMembershipRepository repository,
            ICommandBus commandBus,
            ILogger<TenantMembershipService> logger
            ) : base(repository, commandBus, logger)
        {
        }
    }
}
