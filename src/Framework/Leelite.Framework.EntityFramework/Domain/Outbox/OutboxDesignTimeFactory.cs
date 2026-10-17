using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Leelite.Framework.EntityFramework.Domain.Outbox
{
    public class OutboxDesignTimeFactory : IDesignTimeDbContextFactory<OutboxContext>
    {
        public OutboxContext CreateDbContext(string[] args)
        {
            var optionsBuilder = new DbContextOptionsBuilder<OutboxContext>();
            optionsBuilder.UseNpgsql("Host=127.0.0.1;Database=leelite;Username=postgres;Password=pgadmin");
            return new OutboxContext(optionsBuilder.Options);
        }
    }
}
