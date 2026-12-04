using Leelite.AspNetCore.Modular;
using Leelite.Core.Module.Dependency;
using Leelite.Framework.WebApi.Authorization;

using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Framework.WebApi
{
    [DependsOn(typeof(FrameworkModule))]
    public class FrameworkWebApiModule : MvcModuleBase
    {
        public override void MvcBuild(IMvcBuilder builder)
        {
            builder.ConfigureApplicationPartManager(apm => apm.FeatureProviders.Add(new GenericControllerFeatureProvider()));

            // RESTful 控制器默认授权：未显式标注的动作一律要求管理面 Admin 角色
            builder.AddMvcOptions(o => o.Conventions.Add(new RestfulAuthorizeConvention()));
        }
    }
}
