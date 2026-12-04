using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

using Leelite.AspNetCore.Authorization;
using Leelite.Framework.Domain.Aggregate;
using Leelite.Framework.Domain.Model;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Framework.Service;
using Leelite.Framework.Service.Dtos;
using Leelite.Framework.WebApi;
using Leelite.Framework.WebApi.Authorization;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

using Xunit;

namespace Leelite.Framework.XUnitTest.WebApi
{
    /// <summary>
    /// RestfulAuthorizeConvention 单测：直接构造 ControllerModel/ActionModel，
    /// 不启动宿主。验证 RESTful 派生控制器中未显式授权的动作被追加管理面
    /// Admin 授权元数据（含正确 Policy 与 AuthenticationSchemes，落在动作
    /// selector 的 EndpointMetadata 上）；
    /// 动作级或控制器级任一存在显式 IAuthorizeData 或 IAllowAnonymous
    /// （[AllowAnonymous] 亦属显式标注）即不追加；非 RESTful 控制器不受影响。
    /// </summary>
    public class RestfulAuthorizeConventionTests
    {
        private readonly RestfulAuthorizeConvention _convention = new RestfulAuthorizeConvention();

        [Fact]
        public void Restful_Unannotated_Actions_Append_Admin_Authorize()
        {
            var controller = new ControllerModel(typeof(ConventionBarController).GetTypeInfo(), Array.Empty<object>());
            var get = CreateAction(typeof(ConventionBarController), "Get");
            var custom = CreateAction(typeof(ConventionBarController), "Custom");
            controller.Actions.Add(get);
            controller.Actions.Add(custom);

            _convention.Apply(controller);

            foreach (var action in new[] { get, custom })
            {
                var authorize = SelectorsMetadata(action).OfType<AuthorizeAttribute>()
                    .SingleOrDefault(a => a.Policy == LeeliteAuthorizationDefaults.AdminPolicy);

                Assert.NotNull(authorize);
                Assert.Equal(LeeliteAuthorizationDefaults.AdminSchemes, authorize.AuthenticationSchemes);
            }
        }

        [Fact]
        public void Explicit_Action_Authorize_Not_Overwritten()
        {
            var controller = new ControllerModel(typeof(ConventionBarController).GetTypeInfo(), Array.Empty<object>());

            // 模拟 C 端端点显式标注：租户 Bearer scheme（无 Policy）
            var get = CreateAction(
                typeof(ConventionBarController),
                "Get",
                new AuthorizeAttribute { AuthenticationSchemes = "TenantBearer" });
            controller.Actions.Add(get);

            _convention.Apply(controller);

            // 元数据与原始集合完全一致：恰为显式标注一个，约定未追加、未改动
            var metadata = SelectorsMetadata(get);
            Assert.Single(metadata);
            var explicitAuthorize = Assert.IsType<AuthorizeAttribute>(metadata[0]);
            Assert.Equal("TenantBearer", explicitAuthorize.AuthenticationSchemes);
            Assert.Null(explicitAuthorize.Policy);
        }

        [Fact]
        public void AllowAnonymous_Action_Not_Appended()
        {
            var controller = new ControllerModel(typeof(ConventionBarController).GetTypeInfo(), Array.Empty<object>());

            // [AllowAnonymous] 属显式标注：应当匿名的端点（登录组、健康检查等）不追加管理面授权
            var get = CreateAction(typeof(ConventionBarController), "Get", new AllowAnonymousAttribute());
            controller.Actions.Add(get);

            _convention.Apply(controller);

            // 元数据与原始集合完全一致：恰为 AllowAnonymousAttribute 一个，未追加任何授权
            var metadata = SelectorsMetadata(get);
            Assert.Single(metadata);
            Assert.IsType<AllowAnonymousAttribute>(metadata[0]);
        }

        [Fact]
        public void Non_Restful_Controller_Not_Affected()
        {
            var controller = new ControllerModel(typeof(PlainController).GetTypeInfo(), Array.Empty<object>());
            var list = CreateAction(typeof(PlainController), "List");
            controller.Actions.Add(list);

            _convention.Apply(controller);

            Assert.DoesNotContain(SelectorsMetadata(list), m => m is AuthorizeAttribute);
        }

        [Fact]
        public void Controller_Level_Authorize_Skips_Appending()
        {
            var controller = new ControllerModel(
                typeof(ConventionAuthorizedBarController).GetTypeInfo(),
                new object[] { new AuthorizeAttribute { AuthenticationSchemes = "TenantBearer" } });
            var get = CreateAction(typeof(ConventionAuthorizedBarController), "Get");
            controller.Actions.Add(get);

            _convention.Apply(controller);

            // 控制器级已有显式授权：动作不追加 Admin 授权
            Assert.DoesNotContain(SelectorsMetadata(get), m =>
                m is AuthorizeAttribute a && a.Policy == LeeliteAuthorizationDefaults.AdminPolicy);
        }

        /// <summary>
        /// 构造动作模型（attributes 经构造入口传入，与 DefaultApplicationModelProvider 一致），
        /// 并补一个 selector 使其与真实管道中"动作至少持有一个 selector"的形态一致；
        /// 方法上的标注同时同步进 selector 的 EndpointMetadata——真实管道中
        /// DefaultApplicationModelProvider 会把动作标注复制进端点元数据，
        /// 缺了这层模拟会导致负向用例断言不到约定写入的元数据集合。
        /// </summary>
        private static ActionModel CreateAction(Type controllerType, string methodName, params object[] attributes)
        {
            // RESTful 门面有 Get/Get(id) 同名重载，按名字取首个即可（仅作模型构造用）
            var method = controllerType.GetMethods().First(m => m.Name == methodName);
            var action = new ActionModel(method, attributes);
            var selector = new SelectorModel();

            foreach (var attribute in action.Attributes)
            {
                selector.EndpointMetadata.Add(attribute);
            }

            action.Selectors.Add(selector);
            return action;
        }

        /// <summary>动作所有 selector 的端点元数据汇总（与端点物化时看到的集合一致）</summary>
        private static List<object> SelectorsMetadata(ActionModel action)
        {
            return action.Selectors.SelectMany(s => s.EndpointMetadata).ToList();
        }

        // —— 满足 RESTfulController<,,,,,> 泛型约束的最小 fixture ——

        private class ConventionEntity : Entity<long>, IAggregateRoot<long>
        {
        }

        private class ConventionDto : IDto<long>
        {
            public long Id { get; set; }
        }

        private class ConventionCreateRequest : IRequest
        {
        }

        private class ConventionUpdateRequest : IUpdateRequest<long>
        {
            public long Id { get; set; }
        }

        private class ConventionQueryParameter : PageParameter<ConventionEntity>
        {
            // 仅 fixture 用：满足 GenericParameter→Criterion 抽象成员，恒真条件
            public override Expression<Func<ConventionEntity, bool>> SatisfiedBy()
            {
                return e => true;
            }
        }

        /// <summary>RESTful 派生、自身无任何授权标注的 fixture 控制器</summary>
        private class ConventionBarController : RESTfulController<ConventionEntity, long, ConventionDto, ConventionCreateRequest, ConventionUpdateRequest, ConventionQueryParameter>
        {
            public ConventionBarController(ICrudService<ConventionEntity, long, ConventionDto, ConventionCreateRequest, ConventionUpdateRequest, ConventionQueryParameter> service)
                : base(service)
            {
            }

            // 子类追加的自定义动作（单段字面路径仅作模型构造用，不实际路由）
            [HttpGet("Custom")]
            public IActionResult Custom()
            {
                return Ok();
            }
        }

        /// <summary>RESTful 派生、控制器级显式标注租户 Bearer scheme 的 fixture 控制器</summary>
        [Authorize(AuthenticationSchemes = "TenantBearer")]
        private class ConventionAuthorizedBarController : RESTfulController<ConventionEntity, long, ConventionDto, ConventionCreateRequest, ConventionUpdateRequest, ConventionQueryParameter>
        {
            public ConventionAuthorizedBarController(ICrudService<ConventionEntity, long, ConventionDto, ConventionCreateRequest, ConventionUpdateRequest, ConventionQueryParameter> service)
                : base(service)
            {
            }
        }

        /// <summary>非 RESTful 派生的普通控制器 fixture</summary>
        private class PlainController : ControllerBase
        {
            [HttpGet]
            public IActionResult List()
            {
                return Ok();
            }
        }
    }
}
