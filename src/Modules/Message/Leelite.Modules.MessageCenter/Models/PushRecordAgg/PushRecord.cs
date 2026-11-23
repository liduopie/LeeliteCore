using Leelite.Framework.Domain.Aggregate;
using Leelite.Framework.Models.State;

using System;

namespace Leelite.Modules.MessageCenter.Models.PushRecordAgg
{
    public class PushRecord : AggregateRoot<long>,
        IState<PushState>
    {
        /// <summary>
        /// 自动重试上限：Failed 记录累计失败达到该次数后为终态，
        /// 不再被轮询重投（管理端人工重置 RetriesNum 后可再投）。
        /// </summary>
        public const int MaxRetryCount = 3;

        /// <summary>
        /// 是否仍可自动重试：Failed 且未达重试上限。
        /// </summary>
        public bool Retryable => State == PushState.Failed && RetriesNum < MaxRetryCount;

        /// <summary>
        /// 推送失败落账：State=Failed + 失败计数递增（达 <see cref="MaxRetryCount"/> 后为终态）。
        /// 由 PushJob 在 Provider 返回 false 时统一调用；Remark 错误留痕由各 Provider 自行写入。
        /// </summary>
        public void ApplyPushFailure()
        {
            State = PushState.Failed;
            RetriesNum++;
        }

        /// <summary>
        /// 用户标识
        /// </summary>
        public long UserId { get; set; }

        /// <summary>
        /// 消息Id
        /// </summary>
        public long MessageId { get; set; }

        /// <summary>
        /// 平台Id
        /// </summary>
        public int PlatformId { get; set; }

        /// <summary>
        /// 第三方模版编码
        /// </summary>
        public string TemplateCode { get; set; }

        /// <summary>
        /// 推送内容
        /// 内容是通过模版按照对应平台要求渲染后的数据
        /// </summary>
        public string Content { get; set; }

        /// <summary>
        /// 跳转链接
        /// </summary>
        public string Url { get; set; }

        /// <summary>
        /// 推送状态
        /// </summary>
        public PushState State { get; set; }

        /// <summary>
        /// 重试次数
        /// </summary>
        public int RetriesNum { get; set; }

        /// <summary>
        /// 备注
        /// </summary>
        public string Remark { get; set; }

        /// <summary>
        /// 过期时间
        /// </summary>
        public DateTime ExpirationTime { get; set; }
    }
}
