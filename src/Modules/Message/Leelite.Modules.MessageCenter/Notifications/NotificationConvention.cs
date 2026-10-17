using System;
using System.Linq;
using System.Reflection;

using Leelite.Commons.Convention;
using Leelite.Commons.Host;

using Leelite.Core.Messaging;

using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Modules.MessageCenter.Notifications
{
    /// <summary>
    /// 通知约定：扫描程序集中实现 INotificationEvent 的事件类型，
    /// 为其注册开放泛型桥接处理器（事件 -> 站内消息）。
    /// </summary>
    public class NotificationConvention : IConventionRegistrar
    {
        public void RegisterAssembly(Assembly assembly)
        {
            var services = HostManager.Context.ServiceDescriptors;

            var eventTypes = assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract
                    && typeof(INotificationEvent).IsAssignableFrom(t)
                    && typeof(Leelite.Framework.Domain.Event.IDomainEvent).IsAssignableFrom(t));

            foreach (var eventType in eventTypes)
            {
                var handlerServiceType = typeof(INotificationHandler<>).MakeGenericType(eventType);
                var handlerImplType = typeof(NotificationEventHandler<>).MakeGenericType(eventType);

                services.AddTransient(handlerServiceType, handlerImplType);
            }
        }
    }
}
