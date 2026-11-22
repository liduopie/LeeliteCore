using System.IO;

using HealthChecks.UI.Client;

using Leelite.AspNetCore.Modular;
using Leelite.Commons.Host;
using Leelite.Core.Module;
using Leelite.Core.Module.Dependency;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Modules.HealthChecks.UI
{
    [DependsOn(typeof(HealthChecksModule))]
    public class HealthChecksUIModule : MvcModuleBase
    {
        private bool _enabled = false;

        public override void ConfigureServices(HostContext context)
        {
            var services = context.ServiceDescriptors;

            var config = context.HostServices.GetService<IConfiguration>();
            _enabled = config.GetValue<bool>("HealthChecks");

            if (!_enabled) return;

            services.AddHealthChecksUI(setupSettings: setup =>
            {
                setup.AddHealthCheckEndpoint("HTTP-Api-Basic", "/healthz");
                setup.AddHealthCheckEndpoint("Process", "/health-process");
                setup.AddHealthCheckEndpoint("Database", "/health-database");
            }).AddInMemoryStorage();
        }

        public override void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (!_enabled) return;

            // 健康检查/探活端点必须匿名可达（FallbackPolicy 兜底鉴权下显式豁免，
            // 否则容器/负载均衡探活被 401 拦截）
            app.UseRouting().UseEndpoints(config =>
            {
                config.MapHealthChecks("/health", new HealthCheckOptions
                {
                    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
                }).AllowAnonymous();

                config.MapHealthChecksUI(setup =>
                {
                    setup.AddCustomStylesheet(Path.Combine(this.GetModuleInfo(app.ApplicationServices).DirectoryPath, "assets/dotnet.css"));
                }).AllowAnonymous();

                config.MapHealthChecks("/healthz", new HealthCheckOptions
                {
                    Predicate = r => r.Tags.Count == 0,
                    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
                }).AllowAnonymous();

                config.MapHealthChecks("/health-process", new HealthCheckOptions
                {
                    Predicate = r => r.Tags.Contains("process"),
                    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
                }).AllowAnonymous();

                config.MapHealthChecks("/health-database", new HealthCheckOptions
                {
                    Predicate = r => r.Tags.Contains("database"),
                    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
                }).AllowAnonymous();
            });
        }
    }
}
