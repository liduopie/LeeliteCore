using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Leelite.Modules.IdentityServer.Contexts.DesignTimeFactories
{
    public class OpenIddictDesignTimeFactory : IDesignTimeDbContextFactory<OpenIddictDbContext>
    {
        public OpenIddictDbContext CreateDbContext(string[] args)
        {
            var optionsBuilder = new DbContextOptionsBuilder<OpenIddictDbContext>();
            optionsBuilder.UseNpgsql("Host=127.0.0.1;Database=leelite;Username=postgres;Password=pgadmin");

            return new OpenIddictDbContext(optionsBuilder.Options);
        }
    }
}
