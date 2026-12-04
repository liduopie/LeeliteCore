using System;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Commons.Host;
using Leelite.Framework.Data.Store;
using Leelite.Framework.XUnitTest.TestInfrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace Leelite.Framework.XUnitTest.EntityFramework
{
    /// <summary>
    /// EFStore 写方法的取消令牌透传守护：AddAsync/AddRangeAsync/RemoveAsync/
    /// RemoveRangeAsync 签名收了令牌，必须透传到 SaveChangesAsync（与既有
    /// UpdateAsync/UpdateRangeAsync 对齐——修复前 SaveChangesAsync() 丢弃令牌）。
    /// 前提固化（实测）：内存提供程序的 SaveChangesAsync 对预取消令牌抛
    /// TaskCanceledException（OperationCanceledException 的派生类，断言用
    /// ThrowsAnyAsync 匹配派生类型；查询 API 抛的是 OCE 本身）。首个用例直接
    /// 验证该前提，其余用例据此可判。用 EF Core InMemory provider 跑，不连数据库。
    /// 归入禁并行 collection：本类读写进程级的 HostManager.Context.HostServices，
    /// 用例又会触发 EFStore 上织入的验证切面（构造时访问 HostServices）——不能与
    /// 临时置空它的用例并行。
    /// </summary>
    [Collection(TestCollections.HostManagerStaticState)]
    public class EFStoreTests
    {
        static EFStoreTests()
        {
            // ValidationAspect（EFStore 类上 CommonAspects 的织入切面）构造时从
            // HostServices 解析 ILoggerFactory；测试进程无宿主，按 HubTestHost
            // 同款最小装配补上（??= 不覆盖既有装配）。IValidator 无注册时验证
            // 切面自动跳过，不影响令牌断言。
            HostManager.Context.HostServices ??= new ServiceCollection()
                .AddLogging()
                .BuildServiceProvider();
        }
        /// <summary>最小测试实体（InMemory 约定主键）</summary>
        private sealed class StoreItem
        {
            public int Id { get; set; }

            public string Name { get; set; }
        }

        /// <summary>最小测试 DbContext（InMemory）</summary>
        private sealed class StoreTestDbContext : DbContext
        {
            public StoreTestDbContext(DbContextOptions<StoreTestDbContext> options)
                : base(options)
            {
            }

            public DbSet<StoreItem> Items { get; set; }
        }

        /// <summary>EFStore 最小具体子类</summary>
        private sealed class TestItemStore : EFStore<StoreItem>
        {
            public TestItemStore(DbContext dbcontext) : base(dbcontext)
            {
            }
        }

        /// <summary>建 InMemory 上下文 + 种子三行</summary>
        private static (TestItemStore Store, StoreTestDbContext Context, StoreItem Seeded) CreateSeededStore()
        {
            var options = new DbContextOptionsBuilder<StoreTestDbContext>()
                .UseInMemoryDatabase($"efstore-{Guid.NewGuid()}")
                .Options;

            var context = new StoreTestDbContext(options);

            var seeded = new StoreItem { Id = 1, Name = "alpha" };
            context.Items.AddRange(
                seeded,
                new StoreItem { Id = 2, Name = "alpha" },
                new StoreItem { Id = 3, Name = "beta" });
            context.SaveChanges();

            return (new TestItemStore(context), context, seeded);
        }

        /// <summary>建 InMemory 上下文（不播种）</summary>
        private static (TestItemStore Store, StoreTestDbContext Context) CreateEmptyStore()
        {
            var options = new DbContextOptionsBuilder<StoreTestDbContext>()
                .UseInMemoryDatabase($"efstore-{Guid.NewGuid()}")
                .Options;

            var context = new StoreTestDbContext(options);

            return (new TestItemStore(context), context);
        }

        /// <summary>预取消令牌（构造即已取消——令牌透传断言用）</summary>
        private static CancellationToken CanceledToken => new CancellationToken(canceled: true);

        /// <summary>内存提供程序 SaveChangesAsync 响应预取消令牌（四个写方法用例的前提）</summary>
        [Fact]
        public async Task SaveChangesAsync_Responds_To_Canceled_Token()
        {
            var (_, context) = CreateEmptyStore();

            using (context)
            {
                context.Items.Add(new StoreItem { Id = 1, Name = "alpha" });

                // 实测抛 TaskCanceledException（OCE 派生类）——ThrowsAnyAsync 匹配派生类型
                await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => context.SaveChangesAsync(CanceledToken));
            }
        }

        // ---- 四个写方法：令牌必须透传到 SaveChangesAsync ----

        [Fact]
        public async Task AddAsync_Passes_CancellationToken_To_SaveChanges()
        {
            var (store, context) = CreateEmptyStore();

            using (context)
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => store.AddAsync(new StoreItem { Id = 1, Name = "alpha" }, CanceledToken));
            }
        }

        [Fact]
        public async Task AddRangeAsync_Passes_CancellationToken_To_SaveChanges()
        {
            var (store, context) = CreateEmptyStore();

            using (context)
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => store.AddRangeAsync(
                        new[] { new StoreItem { Id = 1, Name = "alpha" } }, CanceledToken));
            }
        }

        [Fact]
        public async Task RemoveAsync_Passes_CancellationToken_To_SaveChanges()
        {
            var (store, context, seeded) = CreateSeededStore();

            using (context)
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => store.RemoveAsync(seeded, CanceledToken));
            }
        }

        [Fact]
        public async Task RemoveRangeAsync_Passes_CancellationToken_To_SaveChanges()
        {
            var (store, context, seeded) = CreateSeededStore();

            using (context)
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => store.RemoveRangeAsync(new[] { seeded }, CanceledToken));
            }
        }
    }
}
