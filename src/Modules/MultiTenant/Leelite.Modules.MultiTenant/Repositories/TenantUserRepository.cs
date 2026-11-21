using Leelite.Framework.Domain.Repository;
using Leelite.Framework.Domain.UnitOfWork;
using Leelite.Modules.MultiTenant.Contexts;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

namespace Leelite.Modules.MultiTenant.Repositories
{
    public interface ITenantUserRepository : IRepository<TenantUser, long>
    {
    }

    public class TenantUserRepository : EFRepository<TenantUser, long>, ITenantUserRepository
    {
        public TenantUserRepository(MultiTenantContext dbContext, IUnitOfWork unitOfWork) : base(dbContext, unitOfWork) { }
    }
}
