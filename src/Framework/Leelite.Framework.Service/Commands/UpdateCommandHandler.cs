using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Leelite.Core.Mapper;
using Leelite.Framework.Domain.Aggregate;
using Leelite.Framework.Domain.Command;
using Leelite.Framework.Domain.Event;
using Leelite.Framework.Domain.Repository;
using Leelite.Framework.Service.Dtos;
using Leelite.Framework.Service.Events;

namespace Leelite.Framework.Service.Commands
{
    public class UpdateCommandHandler<TUpdateRequest, TDto, TEntity, TKey> : ICommandHandler<UpdateCommand<TUpdateRequest, TDto, TEntity, TKey>, TDto>
         where TEntity : IAggregateRoot<TKey>
         where TKey : IEquatable<TKey>
         where TUpdateRequest : IUpdateRequest<TKey>
    {
        private readonly IRepository<TEntity, TKey> _repository;
        private readonly IDomainEventBus _domainEventBus;
        private readonly IObjectMapper _mapper;

        public UpdateCommandHandler(
            IRepository<TEntity, TKey> repository,
            IDomainEventBus domainEventBus,
            IObjectMapper mapper)
        {
            _repository = repository;
            _domainEventBus = domainEventBus;
            _mapper = mapper;
        }

        public async Task<TDto> Handle(UpdateCommand<TUpdateRequest, TDto, TEntity, TKey> request, CancellationToken cancellationToken)
        {
            // 按主键加载实体再映射补丁（先查再改）。仓储查询默认不跟踪，
            // FindAsync 返回的是游离实例——加载是为了拿到库中现值：请求 DTO
            // 未携带的字段（租户标识/审计字段等）保留现值，补丁后经
            // UpdateAsync 整体落库（全列更新）。
            // 原实现直接 Map 出 detached 实体整体替换——DTO 上没有的字段全落
            // 默认值，租户化实体还会触发写入强制拒绝（实体租户与当前租户不
            // 匹配）。租户化实体的查询过滤器在此生效，跨租户/不存在的 Id 均不可见。
            var entity = (await _repository.FindAsync(e => e.Id.Equals(request.Source.Id), cancellationToken)).FirstOrDefault();

            if (entity == null)
                throw new KeyNotFoundException($"{typeof(TEntity).Name} 主键 {request.Source.Id} 不存在。");

            _mapper.Map(request.Source, entity);

            await _repository.UpdateAsync(entity);

            await _domainEventBus.PublishAsync(new ModifiedEvent<TEntity>(entity));

            return _mapper.Map<TDto>(entity);
        }
    }
}
