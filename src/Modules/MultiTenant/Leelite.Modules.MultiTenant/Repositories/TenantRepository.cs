using Leelite.Framework.Domain.Repository;
using Leelite.Framework.Domain.UnitOfWork;
using Leelite.Modules.MultiTenant.Contexts;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

namespace Leelite.Modules.MultiTenant.Repositories
{
    public interface ITenantRepository : IRepository<Tenant, string>
    {
    }

    public class TenantRepository : EFRepository<Tenant, string>, ITenantRepository
    {
        public TenantRepository(MultiTenantContext dbContext, IUnitOfWork unitOfWork) : base(dbContext, unitOfWork) { }
    }
}
