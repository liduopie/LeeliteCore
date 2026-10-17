using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Core.Messaging
{
    /// <summary>
    /// 进程内消息分发器：单播路由到唯一处理器，多播遍历全部处理器。
    /// 取代 MediatR 作为 ICommandBus / IDomainEventBus 的内核实现。
    /// </summary>
    public interface IMessageDispatcher
    {
        /// <summary>
        /// 将消息路由到对应的 <see cref="IRequestHandler{TRequest, TResponse}"/> 并返回结果。
        /// </summary>
        Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);

        /// <summary>
        /// 将消息广播给全部 <see cref="INotificationHandler{TNotification}"/> 处理器（按注册顺序依次执行）。
        /// </summary>
        Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default) where TNotification : INotification;

        /// <summary>
        /// 非泛型形式的多播分发（供工作单元等持有事件集合的场景使用）。
        /// </summary>
        Task Publish(object notification, CancellationToken cancellationToken = default);
    }

    public class MessageDispatcher : IMessageDispatcher
    {
        // 消息类型 -> 处理器接口类型的解析缓存，避免每次分发热反射
        private static readonly ConcurrentDictionary<Type, Type> _handlerTypes = new();

        private readonly IServiceProvider _serviceProvider;

        public MessageDispatcher(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));

            var handlerType = _handlerTypes.GetOrAdd(
                request.GetType(),
                type => typeof(IRequestHandler<,>).MakeGenericType(type, typeof(TResponse)));

            var handler = _serviceProvider.GetService(handlerType)
                ?? throw new InvalidOperationException($"未注册消息处理器：{handlerType}");

            var handle = handlerType.GetMethod("Handle", new[] { request.GetType(), typeof(CancellationToken) })!;

            var task = (Task<TResponse>)InvokeHandle(handle, handler, request, cancellationToken);

            return await task.ConfigureAwait(false);
        }

        public async Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default) where TNotification : INotification
        {
            await PublishCore(notification, cancellationToken).ConfigureAwait(false);
        }

        public async Task Publish(object notification, CancellationToken cancellationToken = default)
        {
            await PublishCore(notification, cancellationToken).ConfigureAwait(false);
        }

        private async Task PublishCore(object notification, CancellationToken cancellationToken)
        {
            if (notification is null) throw new ArgumentNullException(nameof(notification));

            var handlerInterface = _handlerTypes.GetOrAdd(
                notification.GetType(),
                type => typeof(INotificationHandler<>).MakeGenericType(type));

            var handle = handlerInterface.GetMethod("Handle", new[] { notification.GetType(), typeof(CancellationToken) })!;

            // 解析该事件的全部处理器并依次执行
            var handlers = (_serviceProvider.GetService(typeof(IEnumerable<>).MakeGenericType(handlerInterface)) as IEnumerable)!;

            foreach (var handler in handlers)
            {
                await ((Task)InvokeHandle(handle, handler, notification, cancellationToken))!.ConfigureAwait(false);
            }
        }

        /// <summary>
        /// 反射调用处理器并透传业务异常（解开 TargetInvocationException 包装）。
        /// </summary>
        private static object InvokeHandle(MethodInfo handle, object handler, object message, CancellationToken cancellationToken)
        {
            try
            {
                return handle.Invoke(handler, new[] { message, cancellationToken })!;
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                throw ex.InnerException;
            }
        }
    }
}
