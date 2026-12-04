using Leelite.Core.Module;

namespace Leelite.Modules.IdentityServer.Admin.Api
{
    /// <summary>
    /// IdentityServer 管理 API 模块。
    /// 管理面授权统一走 LeeliteAuthorizationDefaults.AdminPolicy（由 AddLeeliteWebCore 注册），
    /// 本模块不再自定义授权策略。
    /// </summary>
    public class IdentityServerAdminApiModule : ModuleBase
    {
    }
}
