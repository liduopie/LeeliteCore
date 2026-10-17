using Leelite.Core.Cache;
using Leelite.Core.Mapper;
using Leelite.Core.Messaging;

using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Core
{
    public static class ServiceCollectionExtensions
    {
        public static void AddLeeliteCore(this IServiceCollection services)
        {

            services.AddCache();

            services.AddMapper();

            services.AddSignalR();

            // 进程内消息分发器（自研内核，取代 MediatR）
            services.AddScoped<IMessageDispatcher, MessageDispatcher>();
        }
    }
}
