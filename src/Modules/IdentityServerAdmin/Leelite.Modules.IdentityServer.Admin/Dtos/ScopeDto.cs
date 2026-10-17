using System;
using System.Collections.Generic;

namespace Leelite.Modules.IdentityServer.Admin.Dtos
{
    /// <summary>
    /// OpenIddict 作用域（Scope）管理 DTO。
    /// </summary>
    public class ScopeDto
    {
        public string Name { get; set; }

        public string DisplayName { get; set; }

        public string Description { get; set; }

        public IList<string> Resources { get; set; } = new List<string>();
    }
}
