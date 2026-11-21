using System.Collections.Generic;
using System.Text.Json;

using Leelite.Modules.MessageCenter.Models.MessageTypeAgg;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leelite.Modules.MessageCenter.Contexts.Configurations
{
    public class MessageTypeConfiguration : IEntityTypeConfiguration<MessageType>
    {
        public void Configure(EntityTypeBuilder<MessageType> builder)
        {
            builder.HasKey(u => u.Id);
            builder.ToTable(TableConsts.MessageType);

            builder.Property(u => u.Name).HasMaxLength(256);
            builder.Property(u => u.Code).HasMaxLength(256);
            builder.Property(u => u.Topic).HasMaxLength(256);

            builder.Property(u => u.TitleTemplate).HasMaxLength(512);
            builder.Property(u => u.DescriptionTemplate).HasMaxLength(512);

            builder.Property(u => u.Schema);
            builder.Property(u => u.PushStrategy);
            // json 列显式转换器：Npgsql 8+ 不再隐式动态序列化集合
            builder.Property(u => u.PushPlatform).HasColumnType("json").HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>());

            builder.Property(u => u.ValidDays);
            builder.Property(u => u.IsEnabled);
        }
    }
}
