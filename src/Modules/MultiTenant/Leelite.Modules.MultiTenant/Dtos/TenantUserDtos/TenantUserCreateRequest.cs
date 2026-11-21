using Leelite.Framework.Service.Dtos;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

namespace Leelite.Modules.MultiTenant.Dtos.TenantUserDtos
{
    public class TenantUserCreateRequest : IRequest
    {
        public string UserName { get; set; }
        public string Password { get; set; }
        public TenantUserType UserType { get; set; } = TenantUserType.Member;
        public string? NickName { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
    }
}
