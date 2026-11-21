using Leelite.Modules.MultiTenant.MultiTenant;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppHost
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddSharedConnection();

            services.AddLeeliteWebCore();
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            // 多租户解析插在 UseAuthentication 之后（声明策略需要已认证用户上下文）
            app.UseLeeliteWebCore(env, pipeline => pipeline.UseMultiTenantCore());
        }
    }
}