using System;
using System.Linq;
using System.Linq.Expressions;

using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Domain.Context;
using Leelite.Modules.MultiTenant.Models.TenantAgg;

using Microsoft.EntityFrameworkCore;

namespace Leelite.Modules.MultiTenant.Contexts
{
    public class MultiTenantContext : EFDbContext
    {
        public MultiTenantContext(DbContextOptions<MultiTenantContext> options) : base(options) { }

        public DbSet<Tenant> Tenants => Set<Tenant>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.ApplyConfiguration(new Configurations.TenantConfiguration());
        }
    }
}
