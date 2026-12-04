using System;
using System.Linq;
using System.Linq.Expressions;

using Leelite.Framework.Data.Store;

using Microsoft.EntityFrameworkCore;

using Xunit;

namespace Leelite.Framework.XUnitTest.EntityFramework
{
    /// <summary>
    /// EFAbstractStore.AsQueryable 行为守护（谓词应用 + 查询根不被污染）：
    /// 带 predicate 时返回按谓词过滤的查询；无参时返回全部；带谓词调用之后再
    /// 无参调用仍是全部——过滤结果不得写回共享查询根（Queryable 字段，它是
    /// 跨调用共享的）。用 EF Core InMemory provider 跑，不连数据库。
    /// </summary>
    public class EFAbstractStoreTests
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

        /// <summary>EFAbstractStore 最小具体子类</summary>
        private sealed class TestItemStore : EFAbstractStore<StoreItem>
        {
            public TestItemStore(DbContext dbcontext) : base(dbcontext)
            {
            }
        }

        /// <summary>建 InMemory 上下文 + 种子三行（alpha 两行、beta 一行）</summary>
        private static (TestItemStore Store, StoreTestDbContext Context) CreateSeededStore()
        {
            var options = new DbContextOptionsBuilder<StoreTestDbContext>()
                .UseInMemoryDatabase($"efabstract-store-{Guid.NewGuid()}")
                .Options;

            var context = new StoreTestDbContext(options);

            context.Items.AddRange(
                new StoreItem { Id = 1, Name = "alpha" },
                new StoreItem { Id = 2, Name = "alpha" },
                new StoreItem { Id = 3, Name = "beta" });
            context.SaveChanges();

            return (new TestItemStore(context), context);
        }

        /// <summary>谓词：只取 Name == "alpha" 的实体</summary>
        private static Expression<Func<StoreItem, bool>> AlphaOnly => item => item.Name == "alpha";

        [Fact]
        public void AsQueryable_WithPredicate_Returns_Only_Matching_Entities()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                var list = store.AsQueryable(AlphaOnly).ToList();

                Assert.Equal(2, list.Count);
                Assert.All(list, item => Assert.Equal("alpha", item.Name));
            }
        }

        [Fact]
        public void AsQueryable_WithoutPredicate_Returns_All_Entities()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                Assert.Equal(3, store.AsQueryable().ToList().Count);
            }
        }

        [Fact]
        public void AsQueryable_WithPredicate_Does_Not_Pollute_Query_Root()
        {
            var (store, context) = CreateSeededStore();

            using (context)
            {
                // 带谓词调用一次：只返回满足条件的实体
                Assert.Equal(2, store.AsQueryable(AlphaOnly).ToList().Count);

                // 再无参调用：查询根未被谓词污染，仍返回全部
                Assert.Equal(3, store.AsQueryable().ToList().Count);
            }
        }
    }
}
