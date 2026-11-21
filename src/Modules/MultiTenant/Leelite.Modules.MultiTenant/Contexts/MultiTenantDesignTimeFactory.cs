using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Leelite.Modules.MultiTenant.Contexts
{
    public class MultiTenantDesignTimeFactory : IDesignTimeDbContextFactory<MultiTenantContext>
    {
        public MultiTenantContext CreateDbContext(string[] args)
        {
            var optionsBuilder = new DbContextOptionsBuilder<MultiTenantContext>();
            optionsBuilder.UseNpgsql("Host=127.0.0.1;Database=leelite;Username=postgres;Password=pgadmin");

            return new MultiTenantContext(optionsBuilder.Options, new MultiTenant.TenantInfoHolder());
        }
    }
}
