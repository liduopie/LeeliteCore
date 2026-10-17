using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Leelite.Modules.IdentityServer.Admin.Dtos
{
    /// <summary>
    /// OpenIddict 客户端（Application）管理 DTO。
    /// </summary>
    public class ApplicationDto
    {
        public string ClientId { get; set; }

        public string DisplayName { get; set; }

        public string ClientSecret { get; set; }

        public string ConsentType { get; set; }

        public IList<string> RedirectUris { get; set; } = new List<string>();

        public IList<string> PostLogoutRedirectUris { get; set; } = new List<string>();

        public IList<string> Permissions { get; set; } = new List<string>();
    }
}
