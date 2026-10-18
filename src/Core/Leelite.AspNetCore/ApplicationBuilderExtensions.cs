using Leelite.AspNetCore.Modular;

using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Microsoft.AspNetCore.Builder
{
    public static class ApplicationBuilderExtensions
    {
        public static void UseLeeliteWebCore(this IApplicationBuilder app, IWebHostEnvironment env)
        {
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
            app.UseHttpsRedirection();

            // wwwroot 静态资源（global_assets/layout-assets 由发布编排从
            // LeeliteCore.ClientApp/static 拷入；admin SPA 产物发布至 wwwroot/admin）
            app.UseDefaultFiles();
            app.UseStaticFiles();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseCors();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                endpoints.MapRazorPages();

                // admin SPA（history 路由）：非文件的 /admin/* 请求回退到入口页
                endpoints.MapFallbackToFile("/admin/{**path}", "admin/index.html");
            });

            app.UseModularMvc(env);
        }
    }
}
