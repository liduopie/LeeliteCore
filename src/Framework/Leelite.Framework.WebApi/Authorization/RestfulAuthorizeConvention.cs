using System;
using System.Linq;

using Leelite.AspNetCore.Authorization;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Leelite.Framework.WebApi.Authorization
{
    /// <summary>
    /// RESTful 控制器默认授权约定：基类链上存在 <see cref="RESTfulController{TEntity,TKey,TDto,TCreateRequest,TUpdateRequest,TQueryParameter}"/>
    /// 泛型定义的控制器，若动作与控制器都没有任何 <see cref="IAuthorizeData"/> 或
    /// <see cref="IAllowAnonymous"/>（显式标注即白名单，含 [AllowAnonymous]——应当
    /// 匿名的端点不追加管理面授权；任一层存在则不追加），则向动作 selector 的
    /// EndpointMetadata 追加管理面 Admin 策略授权——读与写一律 Admin。
    /// 已显式标注的动作（如 C 端 [Authorize(AuthenticationSchemes = TenantBearer)]）不受影响。
    /// </summary>
    public class RestfulAuthorizeConvention : IControllerModelConvention
    {
        public void Apply(ControllerModel controller)
        {
            // 仅处理 RESTful 门面派生控制器
            if (!IsRestfulController(controller.ControllerType))
            {
                return;
            }

            // 控制器级已有显式授权或匿名标注：整个控制器视为白名单，不追加
            if (controller.Attributes.OfType<IAuthorizeData>().Any()
                || controller.Attributes.OfType<IAllowAnonymous>().Any())
            {
                return;
            }

            foreach (var action in controller.Actions)
            {
                // 动作级显式授权或匿名标注（如 [AllowAnonymous]）优先，不追加
                if (action.Attributes.OfType<IAuthorizeData>().Any()
                    || action.Attributes.OfType<IAllowAnonymous>().Any())
                {
                    continue;
                }

                foreach (var selector in action.Selectors)
                {
                    selector.EndpointMetadata.Add(new AuthorizeAttribute(LeeliteAuthorizationDefaults.AdminPolicy)
                    {
                        AuthenticationSchemes = LeeliteAuthorizationDefaults.AdminSchemes
                    });
                }
            }
        }

        /// <summary>沿基类链向上找 RESTfulController&lt;,,,,,&gt; 泛型定义</summary>
        private static bool IsRestfulController(Type type)
        {
            var current = type.BaseType;

            while (current != null)
            {
                if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(RESTfulController<,,,,,>))
                {
                    return true;
                }

                current = current.BaseType;
            }

            return false;
        }
    }
}
