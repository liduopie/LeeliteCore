using System;
using System.Linq;
using System.Text.Json;

using Leelite.AspNetCore.Modular;
using Leelite.Commons.Host;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Microsoft.AspNetCore.Builder
{
    public static class ApplicationBuilderExtensions
    {
        /// <summary>
        /// 可选的内部管道插入点：在 UseAuthentication 之后、UseAuthorization 之前执行。
        /// 用于多租户解析等需要已认证用户上下文的横切中间件。
        /// </summary>
        public static void UseLeeliteWebCore(this IApplicationBuilder app, IWebHostEnvironment env, Action<IApplicationBuilder>? configureInner = null)
        {
            // 敏感字段透明加密转换器接入**专用**数据保护 provider（固定应用名
            // Leelite.ProtectedString）：与宿主级 DataProtection（保持默认判别名）
            // 隔离——dp: 密文跨宿主仍互解，认证 cookie 不跨宿主互通。密钥目录与
            // 宿主级同源（DataProtection:KeyDirectory，见 AddLeeliteDataProtection）；
            // 未初始化时转换器退化为明文，设计期/迁移不受影响
            var configuration = HostManager.Context.HostServices.GetService(typeof(IConfiguration)) as IConfiguration;
            Leelite.Framework.EntityFramework.Encryption.ProtectedStringConverter.InitStandalone(
                configuration?["DataProtection:KeyDirectory"]);

            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();

                // 动态加载的dll 会出现无法获取程序集错误
                // app.UseDatabaseErrorPage();
            }
            else
            {
                // 生产环境未处理异常统一 500 ProblemDetails（见 UseLeeliteProblemDetails），
                // 不再依赖不存在的 HomeController
                app.UseLeeliteProblemDetails();
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            // 已知框架异常（NotFound/租户越权/未授权）语义化短路。
            // 注册在异常页之后：中间件逆序冒泡，异常先经映射（已知类型短路
            // 返回 JSON），未知异常继续冒泡进开发异常页/生产 ExceptionHandler
            app.UseExceptionMapping();

            // 切面层（UnitOfWorkAspect 等无请求上下文的静态层）经此解析器拿到
            // 请求作用域服务，保证 scoped 服务（如 IUnitOfWork）与请求内其余
            // 组件（仓储 Register 等）使用同一实例
            HostManager.Context.ScopeServicesResolver = () =>
            {
                var httpContext = app.ApplicationServices.GetRequiredService<IHttpContextAccessor>().HttpContext;
                return httpContext?.RequestServices;
            };

            app.UseHttpsRedirection();

            // wwwroot 静态资源（global_assets/layout-assets 由发布编排从
            // LeeliteCore.ClientApp/static 拷入；admin SPA 产物发布至 wwwroot/admin）
            app.UseDefaultFiles();
            app.UseStaticFiles();

            app.UseRouting();

            app.UseAuthentication();

            configureInner?.Invoke(app);

            app.UseAuthorization();

            app.UseCors();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                endpoints.MapRazorPages();

                // 健康探针（/health/live 存活、/health/ready 就绪），检查注册见
                // AddLeeliteWebCore；两探针必须显式匿名（见 MapLeeliteHealthEndpoints）
                endpoints.MapLeeliteHealthEndpoints();

                // admin SPA（history 路由）：非文件的 /admin/* 请求回退到入口页。
                // FallbackPolicy 生效后此端点同为 endpoint routing 端点，须显式匿名豁免，
                // 否则未登录访问 /admin/* 会被 401 拦在 SPA 之外（鉴权由 SPA 登录链负责）
                endpoints.MapFallbackToFile("/admin/{**path}", "admin/index.html").AllowAnonymous();
            });

            app.UseModularMvc(env);
        }

        /// <summary>ProblemDetails 响应体的序列化配置（camelCase 属性名）</summary>
        private static readonly JsonSerializerOptions ProblemDetailsJsonOptions = new(JsonSerializerDefaults.Web);

        /// <summary>
        /// 生产环境未处理异常处理器：500 + application/problem+json，Title 固定
        /// 「服务器内部错误」，不携带异常消息与堆栈（内部细节不泄露）；匿名端点
        /// 抛出的异常同样到达本处理器（中间件位于管线最前段）。已知框架异常由其
        /// 后注册的 UseExceptionMapping 逆序冒泡短路，不进入本处理器。internal：
        /// 供 UseLeeliteWebCore 与单测（最小管道）调用。
        /// </summary>
        internal static void UseLeeliteProblemDetails(this IApplicationBuilder app)
        {
            app.UseExceptionHandler(new ExceptionHandlerOptions
            {
                ExceptionHandler = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    context.Response.ContentType = "application/problem+json";

                    var problem = new ProblemDetails
                    {
                        Type = "https://tools.ietf.org/html/rfc9110#section-15.6.1",
                        Title = "服务器内部错误",
                        Status = StatusCodes.Status500InternalServerError,
                    };

                    return context.Response.WriteAsync(
                        JsonSerializer.Serialize(problem, ProblemDetailsJsonOptions));
                },
            });
        }

        /// <summary>
        /// 健康探针端点映射：/health/live 存活探针（不跑任何依赖检查，进程活着即
        /// Healthy，注册了失败的检查也不影响）；/health/ready 就绪探针（按
        /// <see cref="LeeliteHealthCheckTags.Ready"/> tag 过滤，只跑标记为
        /// database 的依赖检查，任一失败 503）。两个端点必须 AllowAnonymous——
        /// 兜底 FallbackPolicy 要求未显式标注的端点已认证，不豁免则编排探针得到
        /// 401。internal：供 UseLeeliteWebCore 与单测（最小管道）调用。
        /// </summary>
        internal static void MapLeeliteHealthEndpoints(this IEndpointRouteBuilder endpoints)
        {
            endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
            endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = registration => registration.Tags.Contains(LeeliteHealthCheckTags.Ready) }).AllowAnonymous();
        }
    }

    /// <summary>
    /// 健康检查 tag 契约。就绪探针（/health/ready）只执行打了
    /// <see cref="Ready"/> tag 的检查——新增就绪类检查须打此 tag（各模块注册
    /// AddDbContextCheck 时已打 "database"）；进程/内存类检查（HealthChecksModule
    /// 的 "process" tag）不属于就绪语义——「依赖可用」与「进程内存健康」是两个
    /// 问题，后者归监控告警，不进就绪判定。
    /// </summary>
    public static class LeeliteHealthCheckTags
    {
        /// <summary>就绪类检查的统一 tag（当前取值与各模块 AddDbContextCheck 的既有 tag 一致）</summary>
        public const string Ready = "database";
    }
}
