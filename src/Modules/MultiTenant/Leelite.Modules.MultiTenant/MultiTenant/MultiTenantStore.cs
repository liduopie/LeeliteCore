using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;

using Leelite.Modules.MultiTenant.Contexts;

using Microsoft.Extensions.DependencyInjection;

using Microsoft.EntityFrameworkCore;

namespace Leelite.Modules.MultiTenant.MultiTenant
{
    /// <summary>
    /// Finbuckle 租户存储：对接 MultiTenantContext 的 Tenant 表。
    /// TenantInfo.Identifier 与 Tenant.Id（业务租户标识）对齐，
    /// 业务配置（微信/联系人等）不进 TenantInfo——业务侧直接查 TenantService。
    /// </summary>
    public class MultiTenantStore : IMultiTenantStore<TenantInfo>
    {
        private readonly IServiceProvider _serviceProvider;

        public MultiTenantStore(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public async Task<TenantInfo?> GetAsync(string id)
        {
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MultiTenantContext>();

            var tenant = await dbContext.Tenants.FirstOrDefaultAsync(t => t.Id == id);

            return Map(tenant);
        }

        public async Task<TenantInfo?> GetByIdentifierAsync(string identifier)
        {
            if (string.IsNullOrEmpty(identifier)) return null;

            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MultiTenantContext>();

            // identifier 两种来路：Name（header/claim 策略）或 ApiKeyHash
            //（ApiKey 策略传入前已哈希——明文不落库）
            var tenant = await dbContext.Tenants.FirstOrDefaultAsync(t => t.Name == identifier || t.ApiKeyHash == identifier);

            return Map(tenant);
        }

        public async Task<IEnumerable<TenantInfo>> GetAllAsync()
        {
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MultiTenantContext>();

            var tenants = await dbContext.Tenants
                .Where(t => t.IsEnabled && !t.IsDeleted)
                .OrderBy(t => t.Name)
                .ToListAsync();

            return tenants.Select(Map).OfType<TenantInfo>();
        }

        public async Task<IEnumerable<TenantInfo>> GetAllAsync(int skip, int take)
        {
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MultiTenantContext>();

            var tenants = await dbContext.Tenants
                .Where(t => t.IsEnabled && !t.IsDeleted)
                .OrderBy(t => t.Name)
                .Skip(skip).Take(take)
                .ToListAsync();

            return tenants.Select(Map).OfType<TenantInfo>();
        }

        public async Task<bool> AddAsync(TenantInfo tenantInfo)
        {
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MultiTenantContext>();

            dbContext.Tenants.Add(new Models.TenantAgg.Tenant
            {
                Id = tenantInfo.Id,
                Name = tenantInfo.Identifier,
                Title = tenantInfo.Name,
                IsEnabled = true,
            });

            await dbContext.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateAsync(TenantInfo tenantInfo)
        {
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MultiTenantContext>();

            var tenant = await dbContext.Tenants.FirstOrDefaultAsync(t => t.Id == tenantInfo.Id);
            if (tenant == null) return false;

            tenant.Name = tenantInfo.Identifier;
            tenant.Title = tenantInfo.Name;

            await dbContext.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RemoveAsync(string identifier)
        {
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MultiTenantContext>();

            var tenant = await dbContext.Tenants.FirstOrDefaultAsync(t => t.Id == identifier || t.Name == identifier);
            if (tenant == null) return false;

            dbContext.Tenants.Remove(tenant);
            await dbContext.SaveChangesAsync();
            return true;
        }

    private static TenantInfo? Map(Models.TenantAgg.Tenant? tenant)
    {
        if (tenant == null) return null;

        return new TenantInfo
        {
            Id = tenant.Id,
            Identifier = tenant.Name,
            Name = tenant.Title,
        };
    }
    }
}
