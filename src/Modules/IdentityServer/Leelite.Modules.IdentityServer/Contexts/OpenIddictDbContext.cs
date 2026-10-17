using Microsoft.EntityFrameworkCore;

namespace Leelite.Modules.IdentityServer.Contexts
{
    /// <summary>
    /// OpenIddict 协议数据上下文（客户端 / 授权 / 令牌 / 作用域存储），
    /// 取代原 IdentityServer4 的 ConfigurationContext 与 PersistedGrantContext。
    /// </summary>
    public class OpenIddictDbContext : DbContext
    {
        public OpenIddictDbContext(DbContextOptions<OpenIddictDbContext> options)
            : base(options) { }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.UseOpenIddict();
        }
    }
}
