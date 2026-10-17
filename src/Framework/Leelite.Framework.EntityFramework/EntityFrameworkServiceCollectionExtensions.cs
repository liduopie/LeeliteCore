using Leelite.Framework.Domain.UnitOfWork;
using Leelite.Framework.EntityFramework.Domain.Outbox;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class EntityFrameworkServiceCollectionExtensions
    {
        public static void AddEFUnitOfWork(this IServiceCollection services)
        {
            // 发件箱与业务同库（Default 连接），事件可靠投递的基础设施
            services.AddDbContext<OutboxContext>("Default");
            services.AddScoped<IOutboxDispatcher, OutboxDispatcher>();
            services.AddScoped<IUnitOfWork, EFUnitOfWork>();
        }
    }
}
