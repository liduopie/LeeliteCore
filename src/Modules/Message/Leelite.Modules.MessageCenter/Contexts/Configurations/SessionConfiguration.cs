using System.Collections.Generic;
using System.Text.Json;

using Leelite.Modules.MessageCenter.Models.SessionAgg;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leelite.Modules.MessageCenter.Contexts.Configurations
{
    public class SessionConfiguration : IEntityTypeConfiguration<Session>
    {
        public void Configure(EntityTypeBuilder<Session> builder)
        {
            builder.HasKey(u => u.Id);
            builder.ToTable(TableConsts.Session);

            builder.Property(u => u.MessageTypeId);
            builder.Property(u => u.Title).HasMaxLength(256);
            builder.Property(u => u.Description).HasMaxLength(512);
            // json 列显式转换器：Npgsql 8+ 不再隐式动态序列化 Dictionary/集合
            builder.Property(u => u.Data).HasColumnType("json").HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<Dictionary<string, string>>(v, (JsonSerializerOptions?)null) ?? new Dictionary<string, string>());
            builder.Property(u => u.UserIds).HasColumnType("json").HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<long>>(v, (JsonSerializerOptions?)null) ?? new List<long>());
            builder.Property(u => u.UserNum);
            builder.Property(u => u.PushNum);

            builder.Property(u => u.CreateTime);
            builder.Property(u => u.State);
            builder.Property(u => u.CompleteTime);
            builder.Property(u => u.ExpirationTime);

            builder.Property(u => u.Remark);
        }
    }
}
