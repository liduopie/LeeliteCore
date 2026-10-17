namespace Leelite.Core.Messaging
{
    /// <summary>
    /// 单播消息（命令 / 查询）标记接口，期望返回 <typeparamref name="TResponse"/>。
    /// </summary>
    /// <typeparam name="TResponse">消息处理结果类型</typeparam>
    public interface IRequest<out TResponse>
    {
    }

    /// <summary>
    /// 无返回值的单播消息标记接口。
    /// </summary>
    public interface IRequest
    {
    }
}
