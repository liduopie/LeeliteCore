using Finbuckle.MultiTenant.EntityFrameworkCore;
using Finbuckle.MultiTenant.EntityFrameworkCore.Extensions;

using Leelite.Modules.MultiTenant.Models.TenantAgg;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leelite.Modules.MultiTenant.Contexts.Configurations
{
    public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
    {
        public void Configure(EntityTypeBuilder<Tenant> builder)
        {
            // 租户注册表是全局数据（租户主体本身不参与行级隔离）
            builder.IsNotMultiTenant();

            builder.HasKey(u => u.Id);
            builder.ToTable(TableConsts.Tenant);

            builder.Property(u => u.Id).HasMaxLength(64);
            builder.Property(u => u.Name).HasMaxLength(64).IsRequired();
            builder.Property(u => u.Title).HasMaxLength(128).IsRequired();
            builder.Property(u => u.Description).HasMaxLength(512);
            builder.Property(u => u.Icon).HasMaxLength(256);

            builder.Property(u => u.WxAppId).HasMaxLength(64);
            builder.Property(u => u.WxAppSecret).HasMaxLength(128);
            builder.Property(u => u.WxOriginalId).HasMaxLength(64);
            builder.Property(u => u.DefaultShareImageUrl).HasMaxLength(512);
            builder.Property(u => u.AppBundleId).HasMaxLength(128);

            builder.Property(u => u.ApiKey).HasMaxLength(128);
            builder.Property(u => u.ContactName).HasMaxLength(64);
            builder.Property(u => u.ContactPhone).HasMaxLength(32);

            builder.HasIndex(u => u.Name).IsUnique();
            builder.HasIndex(u => u.ApiKey);
        }
    }
}
