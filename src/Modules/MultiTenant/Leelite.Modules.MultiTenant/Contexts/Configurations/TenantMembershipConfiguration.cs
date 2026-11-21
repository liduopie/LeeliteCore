using Leelite.Modules.MultiTenant.Models.TenantAgg;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leelite.Modules.MultiTenant.Contexts.Configurations
{
    public class TenantMembershipConfiguration : IEntityTypeConfiguration<TenantMembership>
    {
        public void Configure(EntityTypeBuilder<TenantMembership> builder)
        {
            builder.HasKey(m => m.Id);
            builder.ToTable(TableConsts.TenantMembership);

            builder.Property(m => m.TenantId).HasMaxLength(64).IsRequired();
            builder.Property(m => m.Quotas).HasColumnType("jsonb");
            builder.Property(m => m.Features).HasColumnType("jsonb");
            builder.Property(m => m.CancelReason).HasMaxLength(500);
            builder.Property(m => m.Remark).HasMaxLength(500);

            builder.Property(m => m.CreatorId).HasMaxLength(64);
            builder.Property(m => m.Creator).HasMaxLength(64);
            builder.Property(m => m.LastModifierId).HasMaxLength(64);
            builder.Property(m => m.Modifier).HasMaxLength(64);

            builder.HasIndex(m => m.TenantId);
            builder.HasIndex(m => m.PaymentOrderId);
        }
    }
}
