using Finbuckle.MultiTenant.EntityFrameworkCore;
using Finbuckle.MultiTenant.EntityFrameworkCore.Extensions;

using Leelite.Framework.EntityFramework.Encryption;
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

            // 微信密钥敏感：透明加密存储（dp: 前缀格式，历史明文兼容）；
            // 加密后不可数据库侧查询，仅整存整取
            builder.Property(u => u.WxAppSecret)
                .HasMaxLength(512)
                .HasConversion(ProtectedStringConverter.For("tenant.wx-app-secret"));

            builder.Property(u => u.WxOriginalId).HasMaxLength(64);
            builder.Property(u => u.DefaultShareImageUrl).HasMaxLength(512);
            builder.Property(u => u.AppBundleId).HasMaxLength(128);

            // ApiKey 是解析策略的查询字段（store 按 ApiKey 查租户），
            // 加密会破坏查询——保持明文，TODO：哈希列方案（查询用哈希+加密原值）
            builder.Property(u => u.ApiKey).HasMaxLength(128);
            builder.Property(u => u.ContactName).HasMaxLength(64);
            builder.Property(u => u.ContactPhone).HasMaxLength(32);

            builder.HasIndex(u => u.Name).IsUnique();
            builder.HasIndex(u => u.ApiKey);
        }
    }
}
