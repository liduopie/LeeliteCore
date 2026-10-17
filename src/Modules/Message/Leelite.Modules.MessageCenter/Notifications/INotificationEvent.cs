namespace Leelite.Modules.MessageCenter.Notifications
{
    /// <summary>
    /// 通知事件约定：领域事件实现本接口即自动转为站内消息，
    /// 由消息中心按消息类型的推送策略（SignalR / 短信 / 微信 / 推送）投递。
    /// </summary>
    public interface INotificationEvent
    {
        /// <summary>
        /// 收件人用户标识
        /// </summary>
        long UserId { get; }

        /// <summary>
        /// 消息类型 Id（决定标题模板与推送策略）
        /// </summary>
        int MessageTypeId { get; }

        /// <summary>
        /// 消息标题
        /// </summary>
        string Title { get; }

        /// <summary>
        /// 描述信息
        /// </summary>
        string Description { get; }
    }
}
