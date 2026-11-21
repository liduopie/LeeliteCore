using Leelite.Framework.Service.Dtos;

namespace Leelite.Modules.MultiTenant.Dtos.TenantUserDtos
{
    public class TenantUserUpdateRequest : IUpdateRequest<long>
    {
        public long Id { get; set; }
        public string? NickName { get; set; }
        public string? Avatar { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public bool IsEnabled { get; set; }
    }
}
