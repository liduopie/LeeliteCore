using System;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Framework.Data.Query;
using Leelite.Framework.Data.Query.Parameters;
using Leelite.Framework.Data.Store;

using Microsoft.EntityFrameworkCore;

using Xunit;

namespace Leelite.Framework.XUnitTest.EntityFramework
{
    /// <summary>
    /// EFQueryStore 缺省语义守护：无参 Exists/ExistsAsync =「是否有任何记录」、
    /// 无参 FindAsync = 返回全部（与同家族 Count/Find 的缺省语义对齐——修复前
    /// Exists 恒 false、FindAsync 把 null 谓词传给 Where 抛 ArgumentNullException）；
    /// 带谓词的行为不变；取消令牌透传（CountAsync/ExistsAsync/FindAsync 在
    /// 预取消令牌下抛 OperationCanceledException）。用 EF Core InMemory provider
    /// 跑，不连数据库。
    /// </summary>
    public class EFQueryStoreTests
    {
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

        /// <summary>EFQueryStore 最小具体子类</summary>
        private sealed class TestItemQueryStore : EFQueryStore<StoreItem>
        {
            public TestItemQueryStore(DbContext dbcontext) : base(dbcontext)
            {
            }
        }

        /// <summary>建 InMemory 上下文 + 种子三行（alpha 两行、beta 一行）</summary>
        private static (TestItemQueryStore Store, StoreTestDbContext Context) CreateSeededStore()
        {
            var options = new DbContextOptionsBuilder<StoreTestDbContext>()
                .UseInMemoryDatabase($"efquery-store-{Guid.NewGuid()}")
                .Options;

            var context = new StoreTestDbContext(options);

            context.Items.AddRange(
                new StoreItem { Id = 1, Name = "alpha" },
                new StoreItem { Id = 2, Name = "alpha" },
                new StoreItem { Id = 3, Name = "beta" });
            context.SaveChanges();

            return (new TestItemQueryStore(context), context);
        }

        /// <summary>建 InMemory 上下文（不播种）</summary>
        private static (TestItemQueryStore Store, StoreTestDbContext Context) CreateEmptyStore()
        {
            var options = new DbContextOptionsBuilder<StoreTestDbContext>()
                .UseInMemoryDatabase($"efquery-store-{Guid.NewGuid()}")
                .Options;

            var context = new StoreTestDbContext(options);

            return (new TestItemQueryStore(context), context);
        }

        /// <summary>谓词：只取 Name == "alpha" 的实体</summary>
        private static Expression<Func<StoreItem, bool>> AlphaOnly => item => item.Name == "alpha";

        /// <summary>最小分页参数（按名称过滤，供框架自带 PagingQuery 使用）</summary>
        private sealed class TestPageParameter : PageParameter<StoreItem>
        {
            public override Expression<Func<StoreItem, bool>> SatisfiedBy()
                => item => item.Name == "alpha";
        }

        /// <summary>预取消令牌（构造即已取消——令牌透传断言用）</summary>
        private static CancellationToken CanceledToken => new CancellationToken(canceled: true);

        // ---- 无参 Exists / ExistsAsync：是否有任何记录 ----

        [Fact]
        public void Exists_WithoutPredicate_Returns_True_When_Data_Present()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                Assert.True(store.Exists());
            }
        }

        [Fact]
        public void Exists_WithoutPredicate_Returns_False_On_Empty_Store()
        {
            var (store, context) = CreateEmptyStore();

            using (context)
            {
                Assert.False(store.Exists());
            }
        }

        [Fact]
        public async Task ExistsAsync_WithoutPredicate_Returns_True_When_Data_Present()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                Assert.True(await store.ExistsAsync());
            }
        }

        [Fact]
        public async Task ExistsAsync_WithoutPredicate_Returns_False_On_Empty_Store()
        {
            // 空表用例按规格用未取消的令牌（CancellationToken.None）
            var (store, context) = CreateEmptyStore();

            using (context)
            {
                Assert.False(await store.ExistsAsync(null, CancellationToken.None));
            }
        }

        // ---- 无参 FindAsync：返回全部 ----

        [Fact]
        public async Task FindAsync_WithoutPredicate_Returns_All_Entities()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                var list = await store.FindAsync();

                Assert.Equal(3, list.Count);
            }
        }

        // ---- 带谓词：行为不变 ----

        [Fact]
        public void Exists_WithPredicate_Returns_Only_When_Matching()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                Assert.True(store.Exists(AlphaOnly));
                Assert.False(store.Exists(item => item.Name == "gamma"));
            }
        }

        [Fact]
        public async Task ExistsAsync_WithPredicate_Returns_Only_When_Matching()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                Assert.True(await store.ExistsAsync(AlphaOnly));
                Assert.False(await store.ExistsAsync(item => item.Name == "gamma"));
            }
        }

        [Fact]
        public async Task CountAsync_WithPredicate_Counts_Only_Matching()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                Assert.Equal(2, await store.CountAsync(AlphaOnly));
                Assert.Equal(3, await store.CountAsync());
            }
        }

        [Fact]
        public async Task FindAsync_WithPredicate_Returns_Only_Matching()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                var list = await store.FindAsync(AlphaOnly);

                Assert.Equal(2, list.Count);
                Assert.All(list, item => Assert.Equal("alpha", item.Name));
            }
        }

        // ---- 取消令牌透传：预取消令牌下抛 OperationCanceledException ----

        [Fact]
        public async Task CountAsync_Passes_CancellationToken_To_Query()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                await Assert.ThrowsAsync<OperationCanceledException>(
                    () => store.CountAsync(null, CanceledToken));
            }
        }

        [Fact]
        public async Task ExistsAsync_Passes_CancellationToken_To_Query()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                await Assert.ThrowsAsync<OperationCanceledException>(
                    () => store.ExistsAsync(null, CanceledToken));
            }
        }

        [Fact]
        public async Task FindAsync_Passes_CancellationToken_To_Query()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                await Assert.ThrowsAsync<OperationCanceledException>(
                    () => store.FindAsync(null, CanceledToken));
            }
        }

        [Fact]
        public async Task FindPageListAsync_Passes_CancellationToken_To_Query()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                // 框架自带的分页查询对象：内部 CountAsync / ToListAsync 都收令牌
                var query = new PagingQuery<StoreItem, TestPageParameter>(new TestPageParameter());
                query.Paging(1, 10);

                await Assert.ThrowsAsync<OperationCanceledException>(
                    () => store.FindPageListAsync(query, CanceledToken));
            }
        }

        // ---- 带谓词分支的令牌透传（无参分支各有一例，带谓词分支是独立代码路径）----

        [Fact]
        public async Task CountAsync_WithPredicate_Passes_CancellationToken_To_Query()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                await Assert.ThrowsAsync<OperationCanceledException>(
                    () => store.CountAsync(AlphaOnly, CanceledToken));
            }
        }

        [Fact]
        public async Task ExistsAsync_WithPredicate_Passes_CancellationToken_To_Query()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                await Assert.ThrowsAsync<OperationCanceledException>(
                    () => store.ExistsAsync(AlphaOnly, CanceledToken));
            }
        }
    }
}
