using System;
using System.Linq.Expressions;

using Leelite.Framework.Data.Query.Criteria;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Modules.MessageCenter.Models.PushRecordAgg;

namespace Leelite.Modules.MessageCenter.Dtos.PushRecordDtos
{
    public class PushRecordQueryParameter : PageParameter<PushRecord>
    {
        public PushState[] States { get; set; }
        public bool? Expired { get; set; }

        /// <summary>
        /// 可重试视图：把 Failed 且未达重试上限（<see cref="PushRecord.MaxRetryCount"/>）的记录一并纳入
        /// 轮询——谓词为 Waiting OR (Failed AND RetriesNum&lt;MaxRetryCount)。
        /// 仅推送 Job 轮询使用；管理查询保持默认 false（原 States 语义不变）。
        /// </summary>
        public bool RetryFailed { get; set; }

        public override Expression<Func<PushRecord, bool>> SatisfiedBy()
        {
            Criterion<PushRecord> c = new TrueCriterion<PushRecord>();

            if (RetryFailed)
            {
                var waiting = new DirectCriterion<PushRecord>(r => r.State == PushState.Waiting);
                var failedRetryable = new DirectCriterion<PushRecord>(r => r.State == PushState.Failed && r.RetriesNum < PushRecord.MaxRetryCount);

                c &= waiting | failedRetryable;
            }

            if (States != null && States.Length > 0)
                c &= PushRecordCriteria.PushStates(States);

            if (Expired != null)
                c &= PushRecordCriteria.Expired(Expired.Value);

            return c.SatisfiedBy();
        }
    }
}

