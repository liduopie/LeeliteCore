using System.Collections.Generic;
using System.Text.Json;

using Leelite.Modules.MessageCenter.Models.PlatformAgg;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leelite.Modules.MessageCenter.Contexts.Configurations
{
    public class PushPlatformConfiguration : IEntityTypeConfiguration<PushPlatform>
    {
        public void Configure(EntityTypeBuilder<PushPlatform> builder)
        {
            builder.HasKey(u => u.Id);
            builder.ToTable(TableConsts.PushPlatform);

            builder.Property(u => u.Name).HasMaxLength(256);
            builder.Property(u => u.Description).HasMaxLength(512);
            builder.Property(u => u.Code).HasMaxLength(256);
            builder.Property(u => u.ProviderName).HasMaxLength(256);

            // Config（Dictionary）映射 json 列：Npgsql 8+ 不再隐式动态序列化，
            // 显式转换器最稳（全局 EnableDynamicJson 需要自建 NpgsqlDataSource）
            builder.Property(u => u.Config).HasColumnType("json").HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<Dictionary<string, string>>(v, (JsonSerializerOptions?)null) ?? new Dictionary<string, string>());
            builder.Property(u => u.Priority);
            builder.Property(u => u.IsEnabled);
        }
    }
}
