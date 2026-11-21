using System;
using System.Linq;
using System.Threading.Tasks;

using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;

using Microsoft.AspNetCore.Http;

namespace Leelite.Modules.MultiTenant.MultiTenant
{
    /// <summary>
    /// API Key 租户解析策略：从 X-Api-Key 头取 key，按租户的 ApiKey 字段解析租户标识。
    /// 服务外部采集器/集成方等无法使用 cookie 的调用方。
    /// </summary>
    public class ApiKeyTenantStrategy : IMultiTenantStrategy
    {
        private readonly IServiceProvider _serviceProvider;

        public ApiKeyTenantStrategy(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public async Task<string?> GetIdentifierAsync(object context)
        {
            if (context is not HttpContext httpContext) return null;

            var apiKey = httpContext.Request.Headers["X-Api-Key"].FirstOrDefault();
            if (string.IsNullOrEmpty(apiKey)) return null;

            // 经 Finbuckle Store 的 identifier 解析（Tenant.ApiKey 建有索引）
            var store = _serviceProvider.GetService(typeof(IMultiTenantStore<TenantInfo>)) as IMultiTenantStore<TenantInfo>;
            if (store == null) return null;

            var tenantInfo = await store.GetByIdentifierAsync(apiKey);

            return tenantInfo?.Id;
        }
    }
}
