using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Leelite.Modules.MessageCenter.Contexts
{
    public class MessageDesignTimeFactory : IDesignTimeDbContextFactory<MessageContext>
    {
        public MessageContext CreateDbContext(string[] args)
        {
            var optionsBuilder = new DbContextOptionsBuilder<MessageContext>();

            // 数据库 provider 已精简为 Npgsql（MySQL 通道随 provider 清理移除）
            optionsBuilder.UseNpgsql("Host=127.0.0.1;Database=leelite;Username=postgres;Password=pgadmin", c => c.MigrationsAssembly("Leelite.Modules.MessageCenter.PostgreSQL"));

            // EF Core 10 对历史模型注解差异的误报压制（模型与迁移的差异由 AlignEf10 对齐）
            optionsBuilder.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));

            return new MessageContext(optionsBuilder.Options);
        }
    }
}
