using System;

using System.Text.Json.Serialization;

using Leelite.Modules.MultiTenant.Models.TenantUserAgg;

namespace Leelite.Modules.MultiTenant.Dtos.TenantUserDtos
{
    public class TenantTokenDto
    {
        public string AccessToken { get; set; }
        /// <summary>过期时刻（UTC）</summary>
        public DateTime ExpiresAt { get; set; }
        /// <summary>有效期（秒）</summary>
        public int ExpiresIn { get; set; }
        public string UserName { get; set; }
        public string NickName { get; set; }
        public string TenantId { get; set; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public TenantUserType UserType { get; set; }
    }
}
