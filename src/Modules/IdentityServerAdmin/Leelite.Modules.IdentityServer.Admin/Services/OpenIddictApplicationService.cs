using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Modules.IdentityServer.Admin.Dtos;

using OpenIddict.Abstractions;

namespace Leelite.Modules.IdentityServer.Admin.Services
{
    /// <summary>
    /// OpenIddict 客户端管理服务（取代 Skoruba 的 ClientService）。
    /// </summary>
    public interface IOpenIddictApplicationService
    {
        Task<IList<ApplicationDto>> GetListAsync(CancellationToken cancellationToken = default);

        Task<ApplicationDto> GetAsync(string clientId, CancellationToken cancellationToken = default);

        Task CreateAsync(ApplicationDto dto, CancellationToken cancellationToken = default);

        Task UpdateAsync(string clientId, ApplicationDto dto, CancellationToken cancellationToken = default);

        Task DeleteAsync(string clientId, CancellationToken cancellationToken = default);
    }

    public class OpenIddictApplicationService : IOpenIddictApplicationService
    {
        private readonly IOpenIddictApplicationManager _manager;

        public OpenIddictApplicationService(IOpenIddictApplicationManager manager)
        {
            _manager = manager;
        }

        public async Task<IList<ApplicationDto>> GetListAsync(CancellationToken cancellationToken = default)
        {
            var result = new List<ApplicationDto>();
            await foreach (var application in _manager.ListAsync(null, null, cancellationToken))
            {
                result.Add(await ToDtoAsync(application));
            }
            return result;
        }

        public async Task<ApplicationDto> GetAsync(string clientId, CancellationToken cancellationToken = default)
        {
            var application = await _manager.FindByClientIdAsync(clientId, cancellationToken);
            if (application is null) return null;
            return await ToDtoAsync(application);
        }

        public async Task CreateAsync(ApplicationDto dto, CancellationToken cancellationToken = default)
        {
            await _manager.CreateAsync(ToDescriptor(dto), cancellationToken);
        }

        public async Task UpdateAsync(string clientId, ApplicationDto dto, CancellationToken cancellationToken = default)
        {
            var application = await _manager.FindByClientIdAsync(clientId, cancellationToken)
                ?? throw new InvalidOperationException($"客户端 {clientId} 不存在");

            await _manager.DeleteAsync(application, cancellationToken);
            await _manager.CreateAsync(ToDescriptor(dto), cancellationToken);
        }

        public async Task DeleteAsync(string clientId, CancellationToken cancellationToken = default)
        {
            var application = await _manager.FindByClientIdAsync(clientId, cancellationToken);
            if (application is not null)
            {
                await _manager.DeleteAsync(application, cancellationToken);
            }
        }

        private static OpenIddictApplicationDescriptor ToDescriptor(ApplicationDto dto)
        {
            var descriptor = new OpenIddictApplicationDescriptor
            {
                ClientId = dto.ClientId,
                DisplayName = dto.DisplayName,
                ConsentType = string.IsNullOrEmpty(dto.ConsentType) ? OpenIddictConstants.ConsentTypes.Implicit : dto.ConsentType,
            };

            if (!string.IsNullOrEmpty(dto.ClientSecret))
            {
                descriptor.ClientSecret = dto.ClientSecret;
            }

            foreach (var uri in dto.RedirectUris)
            {
                descriptor.RedirectUris.Add(new Uri(uri));
            }

            foreach (var uri in dto.PostLogoutRedirectUris)
            {
                descriptor.PostLogoutRedirectUris.Add(new Uri(uri));
            }

            foreach (var permission in dto.Permissions)
            {
                descriptor.Permissions.Add(permission);
            }

            return descriptor;
        }

        private async Task<ApplicationDto> ToDtoAsync(object application)
        {
            var dto = new ApplicationDto
            {
                ClientId = await _manager.GetClientIdAsync(application),
                DisplayName = await _manager.GetDisplayNameAsync(application) as string,
                ConsentType = await _manager.GetConsentTypeAsync(application) as string,
            };

            foreach (var uri in await _manager.GetRedirectUrisAsync(application))
            {
                dto.RedirectUris.Add(uri.ToString());
            }

            foreach (var uri in await _manager.GetPostLogoutRedirectUrisAsync(application))
            {
                dto.PostLogoutRedirectUris.Add(uri.ToString());
            }

            foreach (var permission in await _manager.GetPermissionsAsync(application))
            {
                dto.Permissions.Add(permission);
            }

            return dto;
        }
    }
}
