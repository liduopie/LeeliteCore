using System;

using Leelite.AspNetCore.Modular;
using Leelite.Commons.Host;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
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
            // 敏感字段透明加密转换器接入数据保护提供者（宿主默认已注册
            // DataProtection；未初始化时转换器退化为明文，设计期/迁移不受影响）
            Leelite.Framework.EntityFramework.Encryption.ProtectedStringConverter.Init(
                app.ApplicationServices.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>());

            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();

                // 动态加载的dll 会出现无法获取程序集错误
                // app.UseDatabaseErrorPage();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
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

                // admin SPA（history 路由）：非文件的 /admin/* 请求回退到入口页。
                // FallbackPolicy 生效后此端点同为 endpoint routing 端点，须显式匿名豁免，
                // 否则未登录访问 /admin/* 会被 401 拦在 SPA 之外（鉴权由 SPA 登录链负责）
                endpoints.MapFallbackToFile("/admin/{**path}", "admin/index.html").AllowAnonymous();
            });

            app.UseModularMvc(env);
        }
    }
}
