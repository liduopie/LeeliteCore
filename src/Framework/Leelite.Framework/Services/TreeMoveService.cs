using System;
using System.Linq;
using System.Threading.Tasks;

using Leelite.Commons.Lifetime;
using Leelite.Framework.Domain.Aggregate;
using Leelite.Framework.Domain.Repository;
using Leelite.Framework.Exceptions;
using Leelite.Framework.Models.Tree;

using Microsoft.Extensions.Logging;

// TEntity? 可空标注：实体经 ITree<long?> 的 ParentId 可空推导，与项目整体 nullable 上下文解耦
#nullable enable

namespace Leelite.Framework.Services
{
    /// <summary>树移动领域服务接口（IScope 标记 + 业务接口——约定注册要求）</summary>
    public interface ITreeMoveService : IScope
    {
        /// <summary>移动树节点：防环校验 → 自身 Path/Level 重算 → 子树级联重算</summary>
        Task MoveAsync<TEntity>(
            IRepository<TEntity, long> repository,
            TEntity node,
            long? newParentId,
            string entityLabel)
            where TEntity : class, ITree<long?>, IAggregateRoot<long>;
    }

    /// <summary>
    /// 树移动领域服务（物化路径树通用算法——Hub MasterData 与 Inquiry Catalog
    /// 两份逐字重复实现的框架层收编）。不变量：防环（祖先链检查）、
    /// 子树 Path/Level 一致性。newParentId=null 移到根。
    /// </summary>
    public class TreeMoveService : ITreeMoveService
    {
        private readonly ILogger<TreeMoveService> _logger;

        public TreeMoveService(ILogger<TreeMoveService> logger)
        {
            _logger = logger;
        }

        public async Task MoveAsync<TEntity>(
            IRepository<TEntity, long> repository,
            TEntity node,
            long? newParentId,
            string entityLabel)
            where TEntity : class, ITree<long?>, IAggregateRoot<long>
        {
            var nodeId = node.Id;

            if (newParentId == nodeId)
                throw new BusinessRuleException($"不能将{entityLabel}移动到自身之下。");

            TEntity? parent = null;
            if (newParentId.HasValue)
            {
                parent = (await repository.FindAsync(e => e.Id == newParentId.Value)).FirstOrDefault()
                    ?? throw new BusinessRuleException($"目标父{entityLabel} {newParentId.Value} 不存在。");

                // 防环：沿目标父的祖先链（含目标父自身）检查——链上出现自身即成环。
                // 不能只查 ParentId 指针：父链断裂（历史脏数据）时会漏检。
                var cursor = parent;
                while (cursor != null)
                {
                    if (cursor.Id == nodeId)
                        throw new BusinessRuleException(
                            $"不能将{entityLabel}移动到自己的子树下（会形成环）。");

                    cursor = cursor.ParentId.HasValue
                        ? (await repository.FindAsync(e => e.Id == cursor.ParentId.Value)).FirstOrDefault()
                        : null;
                }
            }

            var oldPath = node.Path;
            var oldLevel = node.Level;

            node.ParentId = newParentId;
            node.Path = parent != null ? $"{parent.Path}{nodeId}/" : $"/{nodeId}/";
            node.Level = parent != null ? parent.Level + 1 : 1;

            // 子树级联重算：Path 前缀替换 + Level 平移
            var levelDelta = node.Level - oldLevel;
            var descendants = await repository.FindAsync(e =>
                e.Path.StartsWith(oldPath) && e.Id != nodeId);

            foreach (var desc in descendants)
            {
                desc.Path = node.Path + desc.Path.Substring(oldPath.Length);
                desc.Level += levelDelta;
                await repository.UpdateAsync(desc);
            }

            await repository.UpdateAsync(node);

            _logger.LogInformation(
                "{Label}移动：{NodeId} → 父 {ParentId}，子树 {Count} 节点级联重算",
                entityLabel, nodeId, newParentId, descendants.Count);
        }
    }
}
