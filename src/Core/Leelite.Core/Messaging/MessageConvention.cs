using System;
using System.Linq;
using System.Reflection;

using Leelite.Commons.Convention;
using Leelite.Commons.Host;

using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Core.Messaging
{
    /// <summary>
    /// 消息处理器约定注册：扫描程序集中的 IRequestHandler / INotificationHandler 实现，
    /// 按其实现的处理器接口注册为瞬态服务（取代 MediatR 的程序集扫描）。
    /// </summary>
    public class MessageConvention : IConventionRegistrar
    {
        public void RegisterAssembly(Assembly assembly)
        {
            var services = HostManager.Context.ServiceDescriptors;

            foreach (var type in assembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract && !t.IsGenericType))
            {
                foreach (var implemented in type.GetInterfaces())
                {
                    if (!implemented.IsGenericType)
                    {
                        continue;
                    }

                    var definition = implemented.GetGenericTypeDefinition();

                    if (definition == typeof(IRequestHandler<,>) || definition == typeof(INotificationHandler<>))
                    {
                        services.AddTransient(implemented, type);
                    }
                }
            }
        }
    }
}
