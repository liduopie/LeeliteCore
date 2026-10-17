using Microsoft.EntityFrameworkCore;

namespace Leelite.Framework.EntityFramework.Domain.Outbox
{
    /// <summary>
    /// 事件发件箱上下文（与业务库同库）。
    /// </summary>
    public class OutboxContext : DbContext
    {
        public OutboxContext(DbContextOptions<OutboxContext> options)
            : base(options) { }

        public DbSet<EventOutbox> EventOutbox { get; set; }
    }
}
