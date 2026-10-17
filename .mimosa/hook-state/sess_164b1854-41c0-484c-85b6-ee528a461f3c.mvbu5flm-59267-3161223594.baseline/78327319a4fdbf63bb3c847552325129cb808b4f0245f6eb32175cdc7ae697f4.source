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

            return new MessageContext(optionsBuilder.Options);
        }
    }
}
