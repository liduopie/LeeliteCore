using System.Collections.Generic;
using System.Text.Json;

using Leelite.Modules.MessageCenter.Models.MessageAgg;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leelite.Modules.MessageCenter.Contexts.Configurations
{
    public class MessageConfiguration : IEntityTypeConfiguration<Message>
    {
        public void Configure(EntityTypeBuilder<Message> builder)
        {
            builder.HasKey(u => u.Id);
            builder.ToTable(TableConsts.Message);

            builder.Property(u => u.SessionId);
            builder.Property(u => u.UserId);
            builder.Property(u => u.MessageTypeId);
            builder.Property(u => u.Title).HasMaxLength(256);
            builder.Property(u => u.Description).HasMaxLength(512);
            // json 列显式转换器：Npgsql 8+ 不再隐式动态序列化 Dictionary
            builder.Property(u => u.Data).HasColumnType("json").HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<Dictionary<string, string>>(v, (JsonSerializerOptions?)null) ?? new Dictionary<string, string>());
            builder.Property(u => u.ReadState);
            builder.Property(u => u.DeliveryState);

            builder.HasSoftDelete();

            builder.Property(u => u.CreateTime);
            builder.Property(u => u.ReadTime);
            builder.Property(u => u.DeleteTime);
            builder.Property(u => u.ExpirationTime);
        }
    }
}
