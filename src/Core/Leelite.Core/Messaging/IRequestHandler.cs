using System.Threading;
using System.Threading.Tasks;

namespace Leelite.Core.Messaging
{
    /// <summary>
    /// 单播消息处理器。
    /// </summary>
    /// <typeparam name="TRequest">消息类型</typeparam>
    /// <typeparam name="TResponse">处理结果类型</typeparam>
    public interface IRequestHandler<in TRequest, TResponse> where TRequest : IRequest<TResponse>
    {
        /// <summary>
        /// 处理消息并返回结果。
        /// </summary>
        Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
    }
}
