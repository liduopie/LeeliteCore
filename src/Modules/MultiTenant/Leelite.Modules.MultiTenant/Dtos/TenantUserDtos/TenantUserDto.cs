using System.Text.Json.Serialization;

using Leelite.Framework.Service.Dtos;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

namespace Leelite.Modules.MultiTenant.Dtos.TenantUserDtos
{
    public class TenantUserDto : IDto<long>
    {
        public long Id { get; set; }
        public string UserName { get; set; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public TenantUserType UserType { get; set; }
        public string? NickName { get; set; }
        public string? Avatar { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? WxOpenId { get; set; }
        public bool IsEnabled { get; set; }
        public string TenantId { get; set; }
    }
}
