using System;
using System.Linq;

using Leelite.Framework.EntityFramework;
using Leelite.Framework.EntityFramework.Encryption;
using Leelite.Framework.EntityFramework.Interceptors;
using Leelite.Framework.XUnitTest.TestInfrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace Leelite.Framework.XUnitTest.EntityFramework
{
    /// <summary>
    /// AddNpgsqlDbContextWithAudit 注册单测：不连库，只验证注册后
    /// DbContextOptions 的装配内容——Npgsql provider 扩展在位、
    /// 审计拦截器经 AddInterceptors 注入且为 DI 单例、迁移期
    /// PendingModelChangesWarning 已被压制、DbContext 可从容器解析。
    /// 解析拦截器会（幂等地）登记 ProtectedStringConverter 的全局解密失败
    /// 回调——归入静态状态 collection，与其他涉静态状态用例串行。
    /// </summary>
    [Collection(TestCollections.ProtectedStringConverterStaticState)]
    public class AddNpgsqlDbContextWithAuditTests
    {
        /// <summary>注册探测用最小 DbContext（无租户/审计基类依赖）</summary>
        private sealed class TestDbContext : DbContext
        {
            public TestDbContext(DbContextOptions<TestDbContext> options)
                : base(options)
            {
            }
        }

        /// <summary>注册并解析 options（用例公共前置）</summary>
        private static (ServiceProvider Provider, DbContextOptions<TestDbContext> Options) BuildRegistered()
        {
            var services = new ServiceCollection();
            services.AddNpgsqlDbContextWithAudit<TestDbContext>(
                "Host=127.0.0.1;Database=probe;Username=postgres;Password=probe");

            var provider = services.BuildServiceProvider();
            return (provider, provider.GetRequiredService<DbContextOptions<TestDbContext>>());
        }

        /// <summary>
        /// BuildRegistered + 用例体 + finally 清理工厂登记的全局解密失败回调——
        /// 解析拦截器会触发 AddAuditInterceptor 工厂的订阅（登记到
        /// ProtectedStringConverter.UnprotectFailed），容器释放后残留会污染
        /// 其他用例的订阅判定，每例结束必须复位
        /// </summary>
        private static void RunRegistered(Action<ServiceProvider, DbContextOptions<TestDbContext>> assert)
        {
            var (provider, options) = BuildRegistered();
            using (provider)
            {
                try
                {
                    assert(provider, options);
                }
                finally
                {
                    ProtectedStringConverter.UnprotectFailed = null;
                }
            }
        }

        [Fact]
        public void Registration_Configures_Npgsql_Extension_And_Audit_Interceptor()
        {
            RunRegistered((provider, options) =>
            {
                // ① UseNpgsql(connectionString) 已生效（Npgsql 扩展在 Extensions 列表）
                Assert.Contains(options.Extensions, e => e.GetType().Name == "NpgsqlOptionsExtension");

                // ② 审计拦截器已注入（解析自 DI 的 AuditSaveChangesInterceptor 单例）
                var core = options.Extensions.OfType<CoreOptionsExtension>().Single();
                Assert.Contains(core.Interceptors, i => i is AuditSaveChangesInterceptor);
            });
        }

        [Fact]
        public void Registration_Suppresses_PendingModelChangesWarning()
        {
            // 与框架 AddDbContext 惯例一致：迁移期全局压制模型差异告警
            RunRegistered((_, options) =>
            {
                var core = options.Extensions.OfType<CoreOptionsExtension>().Single();
                var behavior = core.WarningsConfiguration.GetBehavior(RelationalEventId.PendingModelChangesWarning);

                Assert.Equal(WarningBehavior.Ignore, behavior);
            });
        }

        [Fact]
        public void DbContext_Is_Resolvable_From_Dependency_Injection()
        {
            RunRegistered((provider, _) =>
            {
                // DbContext 构造不建立连接——解析即成功
                using var context = provider.GetRequiredService<TestDbContext>();
                Assert.NotNull(context);
            });
        }

        [Fact]
        public void Audit_Interceptor_Is_Registered_As_Singleton_In_Dependency_Injection()
        {
            // 扩展方法内部已收编 AddAuditInterceptor（TryAddSingleton）——
            // 容器可直接解析到单例，且与 AddInterceptors 注入的是同一实例
            RunRegistered((provider, options) =>
            {
                var resolved = provider.GetRequiredService<AuditSaveChangesInterceptor>();

                Assert.Same(resolved, provider.GetRequiredService<AuditSaveChangesInterceptor>());

                var core = options.Extensions.OfType<CoreOptionsExtension>().Single();
                Assert.Same(resolved, core.Interceptors.OfType<AuditSaveChangesInterceptor>().Single());
            });
        }
    }
}
