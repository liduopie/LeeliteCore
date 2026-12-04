using System;
using System.IO;

using Leelite.AspNetCore.Authorization;
using Leelite.AspNetCore.Modular;
using Leelite.Commons.Host;
using Leelite.Core;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// 登录 cookie scheme 契约常量（"Identity.Application"，与 AddIdentity
        /// 注册侧同源取 IdentityConstants.ApplicationScheme）；本文件命名空间是
        /// Microsoft.Extensions.DependencyInjection，须全限定防名称解析到
        /// Microsoft.Extensions.Identity 层次。
        /// </summary>
        private static readonly string LoginScheme = Microsoft.AspNetCore.Identity.IdentityConstants.ApplicationScheme;

        public static void AddLeeliteWebCore(this IServiceCollection services, Action<IMvcBuilder> builderAction = null)
        {
            // 数据库迁移服务在 ConfigureLeeliteWebCore（HostBuilder 层）注册，先于所有模块的启动服务

            // IHttpContextAccessor（单例）：UseLeeliteWebCore 挂接的作用域解析器依赖它
            services.AddHttpContextAccessor();

            // 业务侧当前用户门面（scoped）：Id/用户名解析经 UserClaimResolver
            // 与审计戳拦截器共用同一份规则
            services.AddScoped<Leelite.AspNetCore.CurrentUser.ICurrentUser, Leelite.AspNetCore.CurrentUser.HttpCurrentUser>();

            // 管理面授权（FallbackPolicy + Admin 策略），注册行为见 AddLeeliteAuthorization。
            // IConfiguration 的取法与各模块一致（此时 HostBuilder 层已构建 HostServices）
            var configuration = HostManager.Context.HostServices.GetService(typeof(IConfiguration)) as IConfiguration;
            services.AddLeeliteAuthorization(configuration);

            // 健康检查注册（/health/live、/health/ready 端点在 UseLeeliteWebCore 映射，
            // 见 MapLeeliteHealthEndpoints）；各模块已各自 AddHealthChecks().
            // AddDbContextCheck 追加数据库就绪检查
            services.AddHealthChecks();

            // DataProtection 统一配置（见 AddLeeliteDataProtection）——必须放在所有
            // Web 宿主都经过的 AddLeeliteWebCore：管理宿主与纯 C 端/worker 宿主要能
            // 互相解密敏感字段密文（ProtectedStringConverter 的 dp: 密文）；不能放在
            // IdentityUIModule（Hub/Inquiry/MultiTenant 模块的 DependsOn 链都不含它，
            // 纯 C 端宿主不加载它）。日志经宿主早期服务解析（同 MultiTenantModule
            // 写法，不在 ConfigureServices 阶段 BuildServiceProvider）
            var loggerFactory = HostManager.Context.HostServices.GetService(typeof(ILoggerFactory)) as ILoggerFactory;
            services.AddLeeliteDataProtection(configuration, loggerFactory?.CreateLogger("Leelite.AspNetCore.ServiceCollectionExtensions"));

            var mvcBuilder = services.AddModularMvc();

            builderAction?.Invoke(mvcBuilder);

            services.AddLeeliteCore();
        }

        /// <summary>
        /// DataProtection 统一配置。独立于 AddLeeliteWebCore 抽出，便于单测直接
        /// 验证注册行为（同 AddLeeliteAuthorization 先例）。
        /// ① 宿主级 DataProtection **不设置应用名**（保持默认判别名，各宿主的
        ///    认证 cookie / 防伪令牌 / OpenIddict 令牌互不互通——浏览器 cookie
        ///    不区分端口，若应用名统一则管理宿主签发的 Identity.Application
        ///    cookie 会被纯 C 端宿主解密并视为已登录）。敏感字段密文的跨宿主
        ///    互解走 ProtectedStringConverter 的专用 provider（固定应用名
        ///    Leelite.ProtectedString，见 InitStandalone）。
        /// ② 密钥持久化目录取配置项 DataProtection:KeyDirectory；配置后宿主启动期
        ///    探测目录可写（失败抛 InvalidOperationException——经 HostManager.Start
        ///    置退出码 1，而不是首个登录/首条敏感写入时才 500）。未配置时打
        ///    LogWarning：有用户 profile 的宿主默认密钥会以**未加密**形式落在
        ///    ~/.aspnet/DataProtection-Keys（容器重启后 cookie 仍有效但依赖
        ///    profile 持久化卷），无 HOME 的容器才退化为进程内 ephemeral、重启
        ///    后登录 cookie 失效。
        /// </summary>
        /// <param name="configuration">配置来源，允许为 null（无配置来源时走缺省）</param>
        /// <param name="logger">警告通道，允许为 null（解析不到时尽力而为不阻断）</param>
        public static void AddLeeliteDataProtection(this IServiceCollection services, IConfiguration configuration, ILogger logger = null)
        {
            var dataProtection = services.AddDataProtection();

            var keyDirectory = configuration?["DataProtection:KeyDirectory"];
            if (!string.IsNullOrEmpty(keyDirectory))
            {
                EnsureKeyDirectoryWritable(keyDirectory);
                dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));
            }
            else
            {
                logger?.LogWarning(
                    "DataProtection:KeyDirectory 未配置——默认密钥落在 ~/.aspnet/DataProtection-Keys" +
                    "（有用户 profile 时未加密存储；无 HOME 的容器退化为进程内 ephemeral，" +
                    "容器重启后登录 cookie 失效、dp: 敏感字段密文亦不可解（读取将退化为原密文占位））。" +
                    "生产容器建议显式配置持久化目录");
            }
        }

        /// <summary>
        /// 宿主启动期探测密钥目录可写（创建目录 + 写删临时文件）：密钥在首次
        /// Protect/Unprotect 时才落盘，目录不可写若不在此暴露，会表现为首个登录
        /// 或首条敏感写入 500
        /// </summary>
        private static void EnsureKeyDirectoryWritable(string keyDirectory)
        {
            try
            {
                Directory.CreateDirectory(keyDirectory);

                var probeFile = Path.Combine(keyDirectory, "leelite-key-directory-probe.tmp");
                File.WriteAllText(probeFile, "probe");
                File.Delete(probeFile);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"DataProtection:KeyDirectory 指向的位置不可写（{keyDirectory}）——密钥无法持久化，宿主启动中止", ex);
            }
        }

        /// <summary>
        /// 注册 Leelite 管理面授权（FallbackPolicy + Admin 策略）。独立于
        /// AddLeeliteWebCore 抽出，便于单测直接验证注册行为；
        /// <paramref name="configuration"/> 允许为 null（无宿主配置来源时全部走缺省）。
        /// </summary>
        /// <remarks>
        /// ① FallbackPolicy——未显式标注 [Authorize]/[AllowAnonymous] 的端点
        ///    一律要求已认证，且只认管理面 cookie 身份。**登录 cookie 实际
        ///    签发在 IdentityConstants.ApplicationScheme（"Identity.Application"，
        ///    AddIdentity 注册）**；CookieAuthenticationDefaults（"Cookies"）是
        ///    IdentityUIModule 显式 AddCookie 的备用 scheme——两者都必须列入，
        ///    否则真实登录 cookie 过不了兜底（B5 演示实测 401 的根因）。
        ///    修复 B1 版 "任一 scheme 通过即可"的残留缺口：TenantBearer（C 端
        ///    JWT）对无标注管理面端点全量关闭——供应商令牌打管理台账/发放/
        ///    冲正等端点一律 401。
        /// ② 显式标注即白名单——C 端端点显式 [Authorize(AuthenticationSchemes
        ///    = TenantAuthDefaults.SchemeName)] 走自己的 policy，不受本兜底
        ///    影响；应当匿名的端点（登录组、健康检查、/admin SPA 回退等）
        ///    显式标注 [AllowAnonymous]。
        /// ③ 纯 C 端宿主（无 Identity 链）须在宿主侧注册同名 cookie handler
        ///    （空注册即可）使 policy 引用可解析——统一走框架收编扩展
        ///    AddLeeliteApiHostAuth()（Inquiry.Host/Hub.Host Startup 已调用）。
        /// ④ AdminPolicy——管理面 Admin 角色策略，供 RestfulAuthorizeConvention
        ///    （RESTful 控制器默认授权）与管理面端点显式引用；scheme 绑定与
        ///    FallbackPolicy 相同（登录 cookie 两种 scheme 均可）。
        /// </remarks>
        public static void AddLeeliteAuthorization(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder(
                        LoginScheme,
                        CookieAuthenticationDefaults.AuthenticationScheme)
                    .RequireAuthenticatedUser()
                    .Build();

                // 管理面角色名解析：配置覆盖 / 缺省回落逻辑统一在
                // ResolveAdminRoleName（Hangfire 面板过滤器共用，不写第二份）
                var adminRole = LeeliteAuthorizationDefaults.ResolveAdminRoleName(configuration);

                options.AddPolicy(LeeliteAuthorizationDefaults.AdminPolicy, policy => policy
                    .AddAuthenticationSchemes(LoginScheme, CookieAuthenticationDefaults.AuthenticationScheme)
                    .RequireAuthenticatedUser()
                    .RequireRole(adminRole));
            });
        }
    }
}
