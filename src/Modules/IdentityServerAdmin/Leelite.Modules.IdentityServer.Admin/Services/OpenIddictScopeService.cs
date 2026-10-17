using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Modules.IdentityServer.Admin.Dtos;

using OpenIddict.Abstractions;

namespace Leelite.Modules.IdentityServer.Admin.Services
{
    /// <summary>
    /// OpenIddict 作用域管理服务（取代 Skoruba 的 ApiScope/ApiResource 服务）。
    /// </summary>
    public interface IOpenIddictScopeService
    {
        Task<IList<ScopeDto>> GetListAsync(CancellationToken cancellationToken = default);

        Task<ScopeDto> GetAsync(string name, CancellationToken cancellationToken = default);

        Task CreateAsync(ScopeDto dto, CancellationToken cancellationToken = default);

        Task UpdateAsync(string name, ScopeDto dto, CancellationToken cancellationToken = default);

        Task DeleteAsync(string name, CancellationToken cancellationToken = default);
    }

    public class OpenIddictScopeService : IOpenIddictScopeService
    {
        private readonly IOpenIddictScopeManager _manager;

        public OpenIddictScopeService(IOpenIddictScopeManager manager)
        {
            _manager = manager;
        }

        public async Task<IList<ScopeDto>> GetListAsync(CancellationToken cancellationToken = default)
        {
            var result = new List<ScopeDto>();
            await foreach (var scope in _manager.ListAsync(null, null, cancellationToken))
            {
                result.Add(await ToDtoAsync(scope));
            }
            return result;
        }

        public async Task<ScopeDto> GetAsync(string name, CancellationToken cancellationToken = default)
        {
            var scope = await _manager.FindByNameAsync(name, cancellationToken);
            if (scope is null) return null;
            return await ToDtoAsync(scope);
        }

        public async Task CreateAsync(ScopeDto dto, CancellationToken cancellationToken = default)
        {
            await _manager.CreateAsync(ToDescriptor(dto), cancellationToken);
        }

        public async Task UpdateAsync(string name, ScopeDto dto, CancellationToken cancellationToken = default)
        {
            var scope = await _manager.FindByNameAsync(name, cancellationToken)
                ?? throw new InvalidOperationException($"作用域 {name} 不存在");

            await _manager.DeleteAsync(scope, cancellationToken);
            await _manager.CreateAsync(ToDescriptor(dto), cancellationToken);
        }

        public async Task DeleteAsync(string name, CancellationToken cancellationToken = default)
        {
            var scope = await _manager.FindByNameAsync(name, cancellationToken);
            if (scope is not null)
            {
                await _manager.DeleteAsync(scope, cancellationToken);
            }
        }

        private static OpenIddictScopeDescriptor ToDescriptor(ScopeDto dto) => new()
        {
            Name = dto.Name,
            DisplayName = dto.DisplayName,
            Description = dto.Description,
        };

        private async Task<ScopeDto> ToDtoAsync(object scope) => new()
        {
            Name = await _manager.GetNameAsync(scope) as string,
            DisplayName = await _manager.GetDisplayNameAsync(scope) as string,
            Description = await _manager.GetDescriptionAsync(scope) as string,
        };
    }
}
