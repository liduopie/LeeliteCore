using Leelite.Framework.Domain.Repository;
using Leelite.Framework.Domain.UnitOfWork;
using Leelite.Modules.MultiTenant.Contexts;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

namespace Leelite.Modules.MultiTenant.Repositories
{
    public interface ITenantMembershipRepository : IRepository<TenantMembership, long>
    {
    }

    public class TenantMembershipRepository : EFRepository<TenantMembership, long>, ITenantMembershipRepository
    {
        public TenantMembershipRepository(MultiTenantContext dbContext, IUnitOfWork unitOfWork) : base(dbContext, unitOfWork) { }
    }
}
