using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using Leelite.Framework.Domain.Command;
using Leelite.Framework.Domain.UnitOfWork;
using Leelite.Framework.Service;
using Leelite.Modules.MultiTenant.Dtos.TenantDtos;
using Leelite.Modules.MultiTenant.Interfaces;
using Leelite.Modules.MultiTenant.Models.TenantAgg;
using Leelite.Modules.MultiTenant.MultiTenant;
using Leelite.Modules.MultiTenant.Repositories;

using Microsoft.Extensions.Logging;

namespace Leelite.Modules.MultiTenant.Services
{
    // 类级触发特性：本类声明的 public 方法织入 DebugLog/ServiceLog/Validation/UnitOfWork
    // 四切面，[UnitOfWork] 按方法过滤生效（不沿继承链传递，子类 override 需各自标注）
    [ServiceAspects]
    public class TenantService : CrudService<Tenant, string, TenantDto, TenantCreateRequest, TenantUpdateRequest, TenantQueryParameter>, ITenantService
    {
        public TenantService(
            ITenantRepository repository,
            ICommandBus commandBus,
            ILogger<TenantService> logger
            ) : base(repository, commandBus, logger)
        {
        }

        public override async Task<TenantDto> CreateAsync(TenantCreateRequest request)
        {
            // Id 留空时自动生成 Guid（业务亦可显式指定）
            if (string.IsNullOrEmpty(request.Id))
            {
                request.Id = Guid.NewGuid().ToString();
            }

            return await base.CreateAsync(request);
        }

        /// <summary>
        /// 重新生成 ApiKey：只存哈希（明文不落库），明文仅本次响应返回一次。
        /// 旧 Key 随哈希覆盖立即失效。
        /// </summary>
        [UnitOfWork]
        public async Task<string> RegenerateApiKeyAsync(string id)
        {
            var entity = (await Repository.FindAsync(e => e.Id == id)).FirstOrDefault()
                ?? throw new KeyNotFoundException($"租户 {id} 不存在。");

            var apiKey = Guid.NewGuid().ToString("N");

            entity.ApiKeyHash = ApiKeyHasher.Hash(apiKey);
            entity.ApiKeyCreatedAt = DateTime.UtcNow;
            await Repository.UpdateAsync(entity);

            return apiKey;
        }
    }
}
