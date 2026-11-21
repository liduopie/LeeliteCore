using Leelite.Framework.Service.Dtos;

namespace Leelite.Modules.MultiTenant.Dtos.TenantUserDtos
{
    /// <summary>
    /// 租户用户登录请求：租户维度由请求解析管线确定（X-Tenant-Id 头 /
    /// X-Api-Key），登录后在令牌内随 tenant_id 声明流转。
    /// </summary>
    public class TenantLoginRequest : IRequest
    {
        public string UserName { get; set; } = default!;
        public string Password { get; set; } = default!;
    }
}
