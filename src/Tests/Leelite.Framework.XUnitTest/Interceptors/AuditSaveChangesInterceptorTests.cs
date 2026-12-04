using System;
using System.Security.Claims;

using Leelite.Framework.EntityFramework.Encryption;
using Leelite.Framework.EntityFramework.Interceptors;
using Leelite.Framework.Models.Audit;
using Leelite.Framework.XUnitTest.TestInfrastructure;

using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace Leelite.Framework.XUnitTest.Interceptors
{
    /// <summary>
    /// AuditSaveChangesInterceptor 用户 Id 解析分支单测（InMemory provider，
    /// 经 context.SaveChanges 触发 SavingChanges 拦截，不连库）：钉住
    /// ResolveUserId(Type) 的 targetType 适配语义与共享 UserClaimResolver
    /// 空串回退在拦截器侧的可观察行为——uid 声明为空串时回退 NameIdentifier，
    /// TKey=string 直接回填、TKey=long 仅在可解析为数值时回填（否则默认 0）、
    /// 两种声明皆缺不填。探针实体主键 Id 与审计字段分离，断言只看 CreatorId。
    /// </summary>
    [Collection(TestCollections.ProtectedStringConverterStaticState)]
    public class AuditSaveChangesInterceptorTests
    {
        /// <summary>string 主键形态的审计探针实体</summary>
        private sealed class AuditedStringEntity : ICreationAudited<string>
        {
            public Guid Id { get; set; }

            public string CreatorId { get; set; }

            public string Creator { get; set; }

            public DateTime? CreationTime { get; set; }
        }

        /// <summary>long 主键形态的审计探针实体</summary>
        private sealed class AuditedLongEntity : ICreationAudited<long>
        {
            public Guid Id { get; set; }

            public long CreatorId { get; set; }

            public string Creator { get; set; }

            public DateTime? CreationTime { get; set; }
        }

        /// <summary>挂审计拦截器的 InMemory 探针 context（每例独立库名）</summary>
        private static ProbeContext BuildContext(ClaimsPrincipal principal)
        {
            var accessor = new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext { User = principal },
            };
            var interceptor = new AuditSaveChangesInterceptor(accessor);

            var options = new DbContextOptionsBuilder<ProbeContext>()
                .UseInMemoryDatabase("audit-interceptor-" + Guid.NewGuid().ToString("N"))
                .Options;

            return new ProbeContext(options, interceptor);
        }

        /// <summary>构造已认证 principal（claims 由用例给定）</summary>
        private static ClaimsPrincipal Authenticated(params Claim[] claims)
            => new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));

        private static Claim Uid(string value) => new Claim("uid", value);
        private static Claim NameIdentifier(string value) => new Claim(ClaimTypes.NameIdentifier, value);

        [Fact]
        public void Empty_Uid_Falls_Back_To_NameIdentifier_For_String_Key()
        {
            // uid=""（存在但空串）→ 回退 NameIdentifier，TKey=string 直接回填
            var context = BuildContext(Authenticated(Uid(""), NameIdentifier("1001")));

            var entity = new AuditedStringEntity();
            context.StringEntities.Add(entity);
            context.SaveChanges();

            Assert.Equal("1001", entity.CreatorId);
        }

        [Fact]
        public void Empty_Uid_Falls_Back_To_Parsable_NameIdentifier_For_Long_Key()
        {
            // 同一 principal：TKey=long 且 NameIdentifier 可解析数值 → 写入该数值
            var context = BuildContext(Authenticated(Uid(""), NameIdentifier("1001")));

            var entity = new AuditedLongEntity();
            context.LongEntities.Add(entity);
            context.SaveChanges();

            Assert.Equal(1001L, entity.CreatorId);
        }

        [Fact]
        public void Empty_Uid_With_Non_Numeric_NameIdentifier_Fills_Default_For_Long_Key()
        {
            // NameIdentifier 非数值：long 适配分支回退默认值 0
            var context = BuildContext(Authenticated(Uid(""), NameIdentifier("name-id-999")));

            var entity = new AuditedLongEntity();
            context.LongEntities.Add(entity);
            context.SaveChanges();

            Assert.Equal(0L, entity.CreatorId);
        }

        [Fact]
        public void Empty_Uid_Without_NameIdentifier_Fills_Nothing()
        {
            // 两种声明皆缺（uid 空串 + 无 NameIdentifier）：不填——
            // string 保持 null、long 保持 0
            var context = BuildContext(Authenticated(Uid("")));

            var stringEntity = new AuditedStringEntity();
            var longEntity = new AuditedLongEntity();
            context.StringEntities.Add(stringEntity);
            context.LongEntities.Add(longEntity);
            context.SaveChanges();

            Assert.Null(stringEntity.CreatorId);
            Assert.Equal(0L, longEntity.CreatorId);
        }

        [Fact]
        public void Resolved_From_Dependency_Injection_Fills_Creator_And_CreatorId_From_Current_User()
        {
            // 经 DI 激活的拦截器（AddAuditInterceptor 工厂注入 IHttpContextAccessor）
            // 必须能填审计身份——生产取用点全走本链路；若工厂退化为无参构造，
            // accessor 恒为 null、CreatorId/Creator 全空只剩时间戳
            var services = new ServiceCollection();
            services.AddHttpContextAccessor();
            services.AddAuditInterceptor();

            using var provider = services.BuildServiceProvider();

            // try 从解析拦截器之前就开始：工厂一执行就登记了全局解密失败回调，
            // 之后任何一步抛异常都必须复位（静态状态不跨用例残留）
            try
            {
                var accessor = provider.GetRequiredService<IHttpContextAccessor>();
                accessor.HttpContext = new DefaultHttpContext
                {
                    User = Authenticated(
                        Uid(""),
                        NameIdentifier("1001"),
                        new Claim(ClaimTypes.Name, "alice")),
                };

                var interceptor = provider.GetRequiredService<AuditSaveChangesInterceptor>();

                var options = new DbContextOptionsBuilder<ProbeContext>()
                    .UseInMemoryDatabase("audit-di-" + Guid.NewGuid().ToString("N"))
                    .Options;

                using var context = new ProbeContext(options, interceptor);

                var entity = new AuditedLongEntity();
                context.LongEntities.Add(entity);
                context.SaveChanges();

                Assert.Equal(1001L, entity.CreatorId);
                Assert.Equal("alice", entity.Creator);
            }
            finally
            {
                ProtectedStringConverter.UnprotectFailed = null;
            }
        }

        /// <summary>挂审计拦截器的 InMemory 探针 context 定义</summary>
        private sealed class ProbeContext : DbContext
        {
            private readonly AuditSaveChangesInterceptor _interceptor;

            public ProbeContext(DbContextOptions<ProbeContext> options, AuditSaveChangesInterceptor interceptor)
                : base(options)
            {
                _interceptor = interceptor;
            }

            public DbSet<AuditedStringEntity> StringEntities { get; set; }

            public DbSet<AuditedLongEntity> LongEntities { get; set; }

            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
                => optionsBuilder.AddInterceptors(_interceptor);
        }
    }
}
