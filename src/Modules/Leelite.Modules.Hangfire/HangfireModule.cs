using Hangfire;
using Hangfire.Console;
using Hangfire.Dashboard;
using Hangfire.PostgreSql;

using Leelite.AspNetCore.Authorization;
using Leelite.AspNetCore.Modular;
using Leelite.Commons.Host;
using Leelite.Core.BackgroundJob;
using Leelite.Core.Modular;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using System;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace Leelite.Modules.Hangfire
{
    public class HangfireModule : MvcModuleBase
    {
        private IModularManager _modularManager;
        private HangfireOptions _hangfireOptions;
        private IConfiguration _configuration;

        public override void ConfigureServices(HostContext context)
        {
            var services = context.ServiceDescriptors;

            var config = context.HostServices.GetService<IConfiguration>();
            _configuration = config;
            _modularManager = context.HostServices.GetService<IModularManager>();

            // 绑定 Hangfire 选项：模块内取值用副本，JobsService 经 IOptions 读取同一份
            _hangfireOptions = config.GetSection(HangfireOptions.SectionName).Get<HangfireOptions>() ?? new HangfireOptions();
            services.Configure<HangfireOptions>(config.GetSection(HangfireOptions.SectionName));

            // Add Hangfire services.
            services.AddHangfire(configuration =>
            {
                configuration
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_170)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UsePostgreSqlStorage(config.GetConnectionString("HangfireConnection"));

                // 关闭 Hangfire 层自动重试（默认 10 次指数退避）——重试语义统一由
                // 业务侧自管（如采集失败走 DataSource 退避曲线），避免双重重试打架
                configuration.UseFilter(new AutomaticRetryAttribute { Attempts = 0 });

                configuration.UseConsole();
            });

            // Add the processing server as IHostedService
            // EnableServer = false 的宿主（如纯 API 实例）只注册服务与面板，不消费任务
            if (_hangfireOptions.EnableServer)
            {
                services.AddHangfireServer(option =>
                {
                    option.ServerName = HangfireOptions.ResolveServerName(
                        _hangfireOptions.ServerName,
                        Assembly.GetEntryAssembly()?.GetName().Name);
                    option.Queues = _hangfireOptions.Queues.ToArray();
                });
            }
        }

        public override void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            var supportedCultures = new[]
            {
                new CultureInfo("zh-CN"),
            };

            app.UseRequestLocalization(new RequestLocalizationOptions
            {
                DefaultRequestCulture = new RequestCulture("zh-CN"),
                // Formatting numbers, dates, etc.
                SupportedCultures = supportedCultures,
                // UI strings that we have localized.
                SupportedUICultures = supportedCultures
            });

            // Make `Back to site` link working for subfolder applications
            // var options = new DashboardOptions { AppPath = "~" };
            // 面板按 DashboardEnabled 决定是否挂载。Hangfire 中间件对 Authorization
            // 与 AsyncAuthorization 两个集合是「与」关系（先后遍历，任一失败即拒）；
            // DashboardOptions 构造默认在 Authorization 放 LocalRequestsOnlyAuthorizationFilter
            // （仅本机放行，非本机请求被拒：匿名 401、已认证被拒 403）。1.8.25 的
            // AsyncAuthorization setter 会在检测到默认集合时自动清空，但该副作用是
            // 隐式行为——这里显式置空集合，准入语义不依赖 setter 实现，抗版本变化：
            // 管理面 cookie 已登录，且 DashboardRequireAdminRole 为真时要求 Admin 角色
            // （拒绝时同样按匿名 401 / 已认证被拒 403 响应，不重定向登录页）
            if (_hangfireOptions.DashboardEnabled)
            {
                app.UseHangfireDashboard("/hangfire", new DashboardOptions
                {
                    Authorization = Array.Empty<IDashboardAuthorizationFilter>(),
                    AsyncAuthorization = new IDashboardAsyncAuthorizationFilter[]
                    {
                        new LeeliteDashboardAuthorizationFilter(
                            _hangfireOptions.DashboardRequireAdminRole,
                            LeeliteAuthorizationDefaults.ResolveAdminRoleName(_configuration)),
                    },
                });
            }

            // 添加类型解释，通过模块加载的dll中查找，默认程序集中是不包含模块dll的
            GlobalConfiguration.Configuration.UseTypeResolver(DefaultTypeResolver);
        }

        public Type DefaultTypeResolver(string typeName)
        {
            return Type.GetType(
                typeName,
                typeResolver: TypeResolver,
                assemblyResolver: ModuleAssemblyResolver,
                throwOnError: true);
        }

        private Assembly ModuleAssemblyResolver(AssemblyName assemblyName)
        {
            foreach (var context in _modularManager.ModuleContexts)
            {
                var res = context.Assemblies.Where(c => c.GetName().Name == assemblyName.FullName).FirstOrDefault();

                if (res != null)
                    return res;
            }

            var publicKeyToken = assemblyName.GetPublicKeyToken();

            try
            {
                return Assembly.Load(assemblyName);
            }
            catch (Exception)
            {
                var shortName = new AssemblyName(assemblyName.Name);
                if (publicKeyToken != null)
                {
                    shortName.SetPublicKeyToken(publicKeyToken);
                }

                return Assembly.Load(shortName);
            }
        }

        private Type TypeResolver(Assembly assembly, string typeName, bool ignoreCase)
        {
            if (typeName.Equals("System.Diagnostics.Debug", StringComparison.Ordinal))
            {
                return typeof(System.Diagnostics.Debug);
            }

            Type type = null;

            assembly = assembly ?? typeof(int).GetTypeInfo().Assembly;
            try
            {
                type = assembly.GetType(typeName, true, ignoreCase);
            }
            catch (Exception)
            {
            }

            return type;
        }
    }
}
