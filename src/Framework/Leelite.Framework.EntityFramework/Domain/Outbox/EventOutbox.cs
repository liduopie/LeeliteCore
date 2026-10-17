using System;

namespace Leelite.Framework.EntityFramework.Domain.Outbox
{
    /// <summary>
    /// 领域事件发件箱：分发失败的事件落库，由后台任务重试投递。
    /// </summary>
    public class EventOutbox
    {
        /// <summary>
        /// 事件 Id（领域事件的 Id 字段）
        /// </summary>
        public long Id { get; set; }

        /// <summary>
        /// 事件类型（程序集限定名，用于反序列化）
        /// </summary>
        public string EventType { get; set; }

        /// <summary>
        /// 事件负载（JSON）
        /// </summary>
        public string Payload { get; set; }

        public DateTime CreatedAt { get; set; }

        public int TryCount { get; set; }

        public DateTime? LastTryAt { get; set; }

        public string LastError { get; set; }
    }
}
