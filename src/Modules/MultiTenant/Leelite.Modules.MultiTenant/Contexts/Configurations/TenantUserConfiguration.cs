using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leelite.Modules.MultiTenant.Contexts.Configurations
{
    public class TenantUserConfiguration : IEntityTypeConfiguration<TenantUser>
    {
        public void Configure(EntityTypeBuilder<TenantUser> builder)
        {
            builder.HasKey(u => u.Id);
            builder.ToTable(TableConsts.TenantUser);

            builder.Property(u => u.UserName).HasMaxLength(64).IsRequired();
            builder.Property(u => u.PasswordHash).HasMaxLength(256).IsRequired();
            builder.Property(u => u.NickName).HasMaxLength(64);
            builder.Property(u => u.Avatar).HasMaxLength(512);
            builder.Property(u => u.Phone).HasMaxLength(32);
            builder.Property(u => u.Email).HasMaxLength(128);
            builder.Property(u => u.WxOpenId).HasMaxLength(64);
            builder.Property(u => u.WxUnionId).HasMaxLength(64);
            builder.Property(u => u.TenantId).HasMaxLength(64).IsRequired();

            builder.HasIndex(u => new { u.TenantId, u.UserName }).IsUnique();
            builder.HasIndex(u => new { u.TenantId, u.WxOpenId });
            builder.HasIndex(u => u.TenantId);
        }
    }
}
