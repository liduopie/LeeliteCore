using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Framework.Domain.Context;
using Leelite.Framework.Domain.UnitOfWork;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Xunit;

namespace Leelite.Framework.XUnitTest.UnitOfWork
{
    /// <summary>
    /// EFUnitOfWork 可组合事务行为单测：嵌套 Begin/Commit 计数、Rollback 幂等、
    /// ExecuteAsync 成功/失败路径、激活后 Register 的 context 加入当前事务、
    /// 空 context 时 Begin fail-fast、Commit 失败恢复、Begin 中途失败自清理、
    /// 未激活时 Commit fail-fast。
    /// 用实现 IDbContext 的内存替身记录 Begin / Use / Commit / Rollback 的
    /// 调用次序（Ops）：CommitTransaction 无守卫（同 EFDbContext——无活动事务时
    /// EF Core 抛 NoActiveTransaction）；RollbackTransaction 保留 CurrentTransaction
    /// 守卫（同 EFDbContext.RollbackTransaction）。
    /// 多 context 用例使用各自独立连接的替身，只验证 UoW 层编排逻辑——真实
    /// EF Core 下不同连接的 context 挂同一事务会抛 TransactionAssociatedWith
    /// DifferentConnection（生产前提是所有已注册 context 共享同一底层连接）。
    /// 不依赖真实数据库（DbConnection/DbTransaction 同为最小内存替身）。
    /// </summary>
    public class UnitOfWorkExecuteTests
    {
        private static EFUnitOfWork BuildUow(params FakeDbContext[] contexts)
        {
            var uow = new EFUnitOfWork(IsolationLevel.ReadCommitted, dispatcher: null, outboxDispatcher: null, loggerFactory: NullLoggerFactory.Instance);

            foreach (var context in contexts)
            {
                uow.Register(context);
            }

            return uow;
        }

        private static int Count(List<string> ops, string op) => ops.Count(o => o == op);

        [Fact]
        public void Begin_Opens_Transaction_On_First_Context_And_Joins_Rest()
        {
            var ctx1 = new FakeDbContext();
            var ctx2 = new FakeDbContext();
            var uow = BuildUow(ctx1, ctx2);

            uow.Begin();

            // 首个 context 开事务，其余 UseTransaction 挂同一事务对象
            Assert.Equal(new[] { "Begin" }, ctx1.Ops);
            Assert.Equal(new[] { "Use" }, ctx2.Ops);
            Assert.Same(ctx1.BegunTransaction, ctx2.LastUsedTransaction);
            Assert.True(uow.IsActive);
        }

        [Fact]
        public void Commit_Commits_All_Contexts_And_Next_Begin_Opens_Fresh_Transaction()
        {
            var ctx1 = new FakeDbContext();
            var ctx2 = new FakeDbContext();
            var uow = BuildUow(ctx1, ctx2);

            uow.Begin();
            var firstTransaction = ctx1.BegunTransaction;
            uow.Commit();

            Assert.Equal(new[] { "Begin", "Commit" }, ctx1.Ops);
            Assert.Equal(new[] { "Use", "Commit" }, ctx2.Ops);
            Assert.False(uow.IsActive);

            // 提交后再次 Begin 必须开新事务，不能复用已提交的事务对象
            uow.Begin();
            Assert.Equal(new[] { "Begin", "Commit", "Begin" }, ctx1.Ops);
            Assert.NotSame(firstTransaction, ctx1.BegunTransaction);
        }

        [Fact]
        public void Nested_Begin_Does_Not_Reopen_Transaction_And_Inner_Commit_Does_Not_Commit()
        {
            var ctx1 = new FakeDbContext();
            var ctx2 = new FakeDbContext();
            var uow = BuildUow(ctx1, ctx2);

            uow.Begin(); // 外层
            uow.Begin(); // 内层嵌套：不重复开事务

            // 内层 Begin 不触达任何 context
            Assert.Equal(new[] { "Begin" }, ctx1.Ops);
            Assert.Equal(new[] { "Use" }, ctx2.Ops);

            uow.Commit(); // 内层提交：只减计数，不动事务

            Assert.Equal(new[] { "Begin" }, ctx1.Ops);
            Assert.True(uow.IsActive);

            uow.Commit(); // 最外层提交：才真正提交

            // 全程调用顺序：开一次事务、提交一次
            Assert.Equal(new[] { "Begin", "Commit" }, ctx1.Ops);
            Assert.Equal(new[] { "Use", "Commit" }, ctx2.Ops);
            Assert.False(uow.IsActive);
        }

        [Fact]
        public async Task Inner_ExecuteAsync_Failure_Rolls_Back_Outermost()
        {
            var ctx1 = new FakeDbContext();
            var ctx2 = new FakeDbContext();
            var uow = BuildUow(ctx1, ctx2);

            uow.Begin(); // 外层手工开启

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => uow.ExecuteAsync(_ => throw new InvalidOperationException("inner-fail")));

            Assert.Equal("inner-fail", exception.Message);

            // 内层失败冒泡：整个 UoW 回滚、没有任何提交、状态重置
            Assert.Equal(new[] { "Begin", "Rollback" }, ctx1.Ops);
            Assert.Equal(new[] { "Use", "Rollback" }, ctx2.Ops);
            Assert.False(uow.IsActive);
        }

        [Fact]
        public async Task Nested_ExecuteAsync_Inner_Failure_Rolls_Back_No_Commit()
        {
            var ctx1 = new FakeDbContext();
            var ctx2 = new FakeDbContext();
            var uow = BuildUow(ctx1, ctx2);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => uow.ExecuteAsync(async _ =>
                {
                    // 内层 ExecuteAsync 失败 → Rollback → 原样重抛
                    await uow.ExecuteAsync(_ => throw new InvalidOperationException("inner"));
                }));

            Assert.Equal("inner", exception.Message);

            // 最外层也回滚、全程没有提交。内层 ExecuteAsync 的 catch 回滚一次、
            // 收回事务；外层 catch 的 Rollback 因无事务且未激活被短路，
            // 不再触达 context（序列只出现一次 Rollback）
            Assert.Equal(new[] { "Begin", "Rollback" }, ctx1.Ops);
            Assert.False(uow.IsActive);
        }

        [Fact]
        public void Begin_Without_Contexts_Throws_InvalidOperationException()
        {
            var uow = new EFUnitOfWork(IsolationLevel.ReadCommitted);

            var exception = Assert.Throws<InvalidOperationException>(uow.Begin);

            // 不再静默空转：消息指明原因与后台路径的正确做法
            Assert.Contains("没有已注册的 DbContext", exception.Message);
            Assert.Contains("作用域", exception.Message);
        }

        [Fact]
        public void Register_After_Active_Joins_Current_Transaction()
        {
            var ctx1 = new FakeDbContext();
            var uow = BuildUow(ctx1);
            uow.Begin();

            // 激活后迟到的 context（如请求中途解析的新仓储）加入当前事务
            var ctx2 = new FakeDbContext();
            uow.Register(ctx2);

            Assert.Equal(new[] { "Use" }, ctx2.Ops);
            Assert.Same(ctx1.BegunTransaction, ctx2.LastUsedTransaction);

            uow.Commit();

            // 加入的 context 参与同一次提交
            Assert.Equal(new[] { "Use", "Commit" }, ctx2.Ops);
        }

        [Fact]
        public async Task ExecuteAsync_Success_Commits_And_Passes_CancellationToken()
        {
            var ctx1 = new FakeDbContext();
            var uow = BuildUow(ctx1);

            using var cts = new CancellationTokenSource();
            CancellationToken observed = default;

            await uow.ExecuteAsync(ct =>
            {
                observed = ct;
                return Task.CompletedTask;
            }, cts.Token);

            // CancellationToken 透传给 action
            Assert.Equal(cts.Token, observed);
            Assert.Equal(new[] { "Begin", "Commit" }, ctx1.Ops);
            Assert.False(uow.IsActive);
        }

        [Fact]
        public async Task ExecuteAsync_Action_Throws_Rolls_Back_And_Rethrows_Original()
        {
            var ctx1 = new FakeDbContext();
            var uow = BuildUow(ctx1);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => uow.ExecuteAsync(_ => throw new InvalidOperationException("boom")));

            // 原异常重抛（类型与消息都保留）
            Assert.Equal("boom", exception.Message);
            Assert.Equal(new[] { "Begin", "Rollback" }, ctx1.Ops);
            Assert.False(uow.IsActive);
        }

        [Fact]
        public async Task ExecuteAsync_T_Returns_Value_And_Commits()
        {
            var ctx1 = new FakeDbContext();
            var uow = BuildUow(ctx1);

            var result = await uow.ExecuteAsync(_ => Task.FromResult(42));

            Assert.Equal(42, result);
            Assert.Equal(new[] { "Begin", "Commit" }, ctx1.Ops);
            Assert.False(uow.IsActive);
        }

        [Fact]
        public void Rollback_Is_Idempotent_Before_Begin_And_On_Repeated_Calls()
        {
            var ctx1 = new FakeDbContext();
            var uow = BuildUow(ctx1);

            // 未激活（从未 Begin）时调用不抛，且不触达 context
            uow.Rollback();
            Assert.Empty(ctx1.Ops);

            uow.Begin();
            uow.Rollback();
            // 重复调用不抛（切面异常路径与 ExecuteAsync 异常路径可能先后回滚同一 UoW）
            uow.Rollback();

            Assert.Equal(1, Count(ctx1.Ops, "Begin"));
            Assert.Equal(1, Count(ctx1.Ops, "Rollback")); // 第二次被短路，不再触达 context
            Assert.False(uow.IsActive);

            // 幂等的实质：回滚后的工作单元可以再次开启全新事务
            uow.Begin();
            Assert.Equal(2, Count(ctx1.Ops, "Begin"));
            Assert.True(uow.IsActive);
        }

        [Fact]
        public void Rollback_Continues_Remaining_Contexts_When_One_Throws()
        {
            var ctx1 = new FakeDbContext();
            var ctx2 = new FakeDbContext();
            var uow = BuildUow(ctx1, ctx2);

            uow.Begin();

            // 第一个 context 回滚失败不能阻断其余 context 被回滚
            ctx1.RollbackError = new InvalidOperationException("rollback failed");

            uow.Rollback();

            Assert.Equal(new[] { "Begin", "Rollback" }, ctx1.Ops);
            Assert.Equal(new[] { "Use", "Rollback" }, ctx2.Ops);
            // ctx1 回滚抛出未完成（计数不增）；ctx2 实际回滚成功
            Assert.Equal(0, ctx1.RolledBackCount);
            Assert.Equal(1, ctx2.RolledBackCount);
            Assert.False(uow.IsActive);
        }

        [Fact]
        public void Rollback_Continues_Remaining_Contexts_When_One_Throws_And_Logs_Error()
        {
            var ctx1 = new FakeDbContext();
            var ctx2 = new FakeDbContext();
            var logger = new RecordingLogger();
            var uow = new EFUnitOfWork(IsolationLevel.ReadCommitted, dispatcher: null, outboxDispatcher: null, loggerFactory: new WrappingLoggerFactory(logger));
            uow.Register(ctx1);
            uow.Register(ctx2);

            uow.Begin();
            ctx1.RollbackError = new InvalidOperationException("rollback failed");

            uow.Rollback();

            // 被吞掉的回滚异常必须留下可观测痕迹：回滚失败意味着数据终态未知（LogError）
            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Error, entry.Level);
            Assert.Contains("rollback failed", entry.Message);
        }

        [Fact]
        public void Commit_Failure_Rolls_Back_All_Rethrows_Original_And_Recovers()
        {
            var ctx1 = new FakeDbContext();
            var ctx2 = new FakeDbContext();
            var uow = BuildUow(ctx1, ctx2);

            uow.Begin();
            var firstTransaction = ctx1.BegunTransaction;
            uow.AddEvent(new object());

            // 首个 context 提交失败（模拟 EF Core 10 提交失败不清 CurrentTransaction）
            ctx1.CommitError = new InvalidOperationException("commit-boom");

            var exception = Assert.Throws<InvalidOperationException>(uow.Commit);

            // 原始提交异常被保留重抛（不是回滚异常取而代之）
            Assert.Equal("commit-boom", exception.Message);

            // 所有 context 都被尝试回滚：ctx1 提交抛出后其事务保留可回滚；
            // ctx2 的提交随循环中断未触达，回滚时无事务被替身守卫跳过（已触达记录）
            Assert.Equal(new[] { "Begin", "Commit", "Rollback" }, ctx1.Ops);
            Assert.Equal(new[] { "Use", "Rollback" }, ctx2.Ops);
            Assert.Equal(1, ctx1.RolledBackCount);

            // 回滚后事件作废
            Assert.Empty(uow.Events);

            // 状态重置后可以再次开启全新事务
            uow.Begin();
            Assert.Equal(2, Count(ctx1.Ops, "Begin"));
            Assert.NotSame(firstTransaction, ctx1.BegunTransaction);
            Assert.True(uow.IsActive);
        }

        [Fact]
        public void Rollback_After_Commit_Is_NoOp()
        {
            var ctx1 = new FakeDbContext();
            var uow = BuildUow(ctx1);

            uow.Begin();
            uow.Commit();

            // 已提交（无事务且未激活）：Rollback 短路返回，不触达 context
            uow.Rollback();

            Assert.Equal(new[] { "Begin", "Commit" }, ctx1.Ops);
            Assert.False(uow.IsActive);
        }

        [Fact]
        public void Commit_Without_Begin_Throws_InvalidOperationException()
        {
            var ctx1 = new FakeDbContext();
            var uow = BuildUow(ctx1);

            // 从未 Begin 即提交：fail-fast，不触达任何 context
            var exception = Assert.Throws<InvalidOperationException>(uow.Commit);

            Assert.Contains("未激活", exception.Message);
            Assert.Empty(ctx1.Ops);
        }

        [Fact]
        public void Commit_After_Rollback_Throws_And_No_Commit_Reaches_Contexts()
        {
            var ctx1 = new FakeDbContext();
            var uow = BuildUow(ctx1);

            uow.Begin();
            uow.Rollback();

            var exception = Assert.Throws<InvalidOperationException>(uow.Commit);

            Assert.Contains("未激活", exception.Message);
            // 回滚后提交被拦下，替身没有任何 Commit 触达
            Assert.Equal(new[] { "Begin", "Rollback" }, ctx1.Ops);
            Assert.False(uow.IsActive);
        }

        [Fact]
        public void Commit_After_Outer_Swallows_Inner_ExecuteAsync_Failure_Throws()
        {
            var ctx1 = new FakeDbContext();
            var uow = BuildUow(ctx1);

            uow.Begin(); // 外层手工开启

            try
            {
                // 内层 ExecuteAsync 失败：回滚整个工作单元后原样重抛
                uow.ExecuteAsync(_ => throw new InvalidOperationException("inner-fail"))
                    .GetAwaiter().GetResult();
            }
            catch (InvalidOperationException)
            {
                // 违规编排：外层吞掉内层异常后继续提交
            }

            // 最后一道防线：未激活守卫必须拦下"吞掉内层异常后继续提交"
            var exception = Assert.Throws<InvalidOperationException>(uow.Commit);

            Assert.Contains("未激活", exception.Message);
            Assert.Contains("内层失败会回滚整个工作单元", exception.Message);
            Assert.Equal(0, Count(ctx1.Ops, "Commit"));
            Assert.False(uow.IsActive);
        }

        [Fact]
        public void Begin_Midway_Failure_Cleans_Up_And_Instance_Is_Reusable()
        {
            var ctx1 = new FakeDbContext();
            var ctx2 = new FakeDbContext();
            var uow = BuildUow(ctx1, ctx2);

            // 第二个 context 挂事务失败（模拟 EF 连接归属校验抛出）：
            // 首个 context 的事务已经开启，Begin 必须自清理而不是留给调用方
            ctx2.UseError = new InvalidOperationException("use-failed");

            var exception = Assert.Throws<InvalidOperationException>(uow.Begin);

            Assert.Equal("use-failed", exception.Message);

            // 失败抛出后已自清理：首个 context 被回滚、事务引用为 null、未激活
            Assert.Equal(new[] { "Begin", "Rollback" }, ctx1.Ops);
            Assert.Equal(new[] { "Use", "Rollback" }, ctx2.Ops);
            Assert.Null(ctx1.CurrentTransaction);
            Assert.False(uow.IsActive);

            // 之后再调 Rollback 是 no-op：不再重复触达 context
            uow.Rollback();

            Assert.Equal(new[] { "Begin", "Rollback" }, ctx1.Ops);
            Assert.Equal(new[] { "Use", "Rollback" }, ctx2.Ops);
            Assert.False(uow.IsActive);

            // 自清理后同一实例可以再次使用：清除注入的失败后再次 Begin 能开新事务
            //（不会复用已回滚的事务对象）
            ctx2.UseError = null;
            uow.Begin();

            Assert.Equal(new[] { "Begin", "Rollback", "Begin" }, ctx1.Ops);
            Assert.Equal(new[] { "Use", "Rollback", "Use" }, ctx2.Ops);
            Assert.NotNull(ctx1.CurrentTransaction);
            Assert.True(uow.IsActive);
        }

        [Fact]
        public async Task ExecuteAsync_Begin_Failure_Cleans_Up_Once()
        {
            var ctx1 = new FakeDbContext();
            var ctx2 = new FakeDbContext();
            var uow = BuildUow(ctx1, ctx2);

            ctx2.UseError = new InvalidOperationException("use-failed");

            // Begin 中途失败时 Begin 自身负责收回已开的事务；ExecuteAsync 的
            // catch 里 Rollback 幂等短路，不重复触达 context（只回滚一次）
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => uow.ExecuteAsync(_ => Task.CompletedTask));

            Assert.Equal("use-failed", exception.Message);
            Assert.Equal(new[] { "Begin", "Rollback" }, ctx1.Ops);
            Assert.Null(ctx1.CurrentTransaction);
            Assert.False(uow.IsActive);
        }

        [Fact]
        public void Rollback_Clears_Events()
        {
            var ctx1 = new FakeDbContext();
            var uow = BuildUow(ctx1);

            uow.Begin();
            uow.AddEvent(new object());
            uow.AddEvent(new object());

            uow.Rollback();

            // 回滚后关联变更未落库，事件作废不得再分发
            Assert.Empty(uow.Events);
        }

        [Fact]
        public async Task Nested_ExecuteAsync_Success_Commits_Once()
        {
            var ctx1 = new FakeDbContext();
            var uow = BuildUow(ctx1);

            var result = await uow.ExecuteAsync(_ => uow.ExecuteAsync(__ => Task.FromResult(42)));

            Assert.Equal(42, result);

            // 双层成功：只开一次事务、只提交一次
            Assert.Equal(new[] { "Begin", "Commit" }, ctx1.Ops);
            Assert.False(uow.IsActive);
        }

        [Fact]
        public void DI_Resolution_Injects_LoggerFactory_Like_Production_Registration()
        {
            // 与生产 EntityFrameworkServiceCollectionExtensions 同形状注册
            // （AddScoped<IUnitOfWork, EFUnitOfWork>()），验证容器构造选择会选中
            // 带 ILoggerFactory 的构造——logger 真正被注入而非恒为 null
            var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
            services.AddScoped<Leelite.Core.Messaging.IMessageDispatcher, Leelite.Core.Messaging.MessageDispatcher>();
            services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
            services.AddScoped<IUnitOfWork, EFUnitOfWork>();

            using var provider = services.BuildServiceProvider();
            var uow = provider.GetRequiredService<IUnitOfWork>();

            var field = typeof(EFUnitOfWork).GetField("_logger", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.NotNull(field);
            Assert.NotNull(field.GetValue(uow));
        }

        /// <summary>
        /// IDbContext 内存替身：记录事务操作调用次序（Ops）。守卫语义对齐
        /// EFDbContext——CommitTransaction 无守卫（无活动事务时抛，同 EF Core
        /// 的 NoActiveTransaction）；RollbackTransaction 保留 CurrentTransaction
        /// 守卫（同 EFDbContext.RollbackTransaction，无事务时跳过）。
        /// 提交失败时保留 CurrentTransaction（模拟 EF Core 10 行为）。
        /// GetConnection 返回独立连接对象以便区分各 context。
        /// </summary>
        private sealed class FakeDbContext : IDbContext
        {
            public List<string> Ops { get; } = new();

            public FakeConnection Connection { get; } = new();

            public DbTransaction BegunTransaction { get; private set; }

            public DbTransaction LastUsedTransaction { get; private set; }

            /// <summary>当前事务（模拟 EF Database.CurrentTransaction）</summary>
            public DbTransaction CurrentTransaction { get; private set; }

            /// <summary>守卫放行后实际执行的回滚次数</summary>
            public int RolledBackCount { get; private set; }

            /// <summary>设定后 CommitTransaction 抛出该异常（提交失败）</summary>
            public Exception CommitError { get; set; }

            /// <summary>设定后 UseTransaction 抛出该异常（Begin 中途失败）</summary>
            public Exception UseError { get; set; }

            /// <summary>设定后 RollbackTransaction 抛出该异常（模拟单个 context 回滚失败）</summary>
            public Exception RollbackError { get; set; }

            public DbConnection GetConnection() => Connection;

            public DbTransaction BeginTransaction(IsolationLevel isolationLevel)
            {
                Ops.Add("Begin");
                BegunTransaction = new FakeTransaction(Connection);
                CurrentTransaction = BegunTransaction;
                return BegunTransaction;
            }

            public Task<DbTransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
                => Task.FromResult(BeginTransaction(isolationLevel));

            public void UseTransaction(DbTransaction transaction)
            {
                Ops.Add("Use");

                if (UseError != null)
                {
                    throw UseError;
                }

                LastUsedTransaction = transaction;
                CurrentTransaction = transaction;
            }

            public void CommitTransaction()
            {
                Ops.Add("Commit");

                // 无守卫（同 EFDbContext.CommitTransaction）：无活动事务时 EF Core
                // 抛 NoActiveTransaction（消息资源名，InvalidOperationException），
                // 替身同样抛出，暴露编排错误而非掩盖
                if (CurrentTransaction == null)
                {
                    throw new InvalidOperationException("The connection does not have any active transactions.");
                }

                if (CommitError != null)
                {
                    // 模拟 EF Core 10：提交失败不清 CurrentTransaction
                    throw CommitError;
                }

                CurrentTransaction = null;
            }

            public void RollbackTransaction()
            {
                Ops.Add("Rollback");

                // 守卫：没有当前事务时跳过（同 EFDbContext.RollbackTransaction）
                if (CurrentTransaction == null)
                {
                    return;
                }

                if (RollbackError != null)
                {
                    throw RollbackError;
                }

                RolledBackCount++;
                CurrentTransaction = null;
            }
        }

        /// <summary>最小 DbConnection 内存替身：仅支撑事务替身的构造</summary>
        private sealed class FakeConnection : DbConnection
        {
            private ConnectionState _state = ConnectionState.Closed;

            public override string ConnectionString { get; set; } = string.Empty;

            public override string Database => "FakeDb";

            public override string DataSource => "Fake";

            public override string ServerVersion => "0.0";

            public override ConnectionState State => _state;

            public override void Open() => _state = ConnectionState.Open;

            public override void Close() => _state = ConnectionState.Closed;

            public override void ChangeDatabase(string databaseName) { }

            protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
                => new FakeTransaction(this);

            protected override DbCommand CreateDbCommand() => throw new NotSupportedException();
        }

        /// <summary>最小 DbTransaction 内存替身：记录 Commit/Rollback 标记</summary>
        private sealed class FakeTransaction : DbTransaction
        {
            public FakeTransaction(DbConnection owner)
            {
                Owner = owner;
            }

            private DbConnection Owner { get; }

            public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;

            protected override DbConnection DbConnection => Owner;

            public override void Commit() { }

            public override void Rollback() { }
        }

        /// <summary>捕获日志的测试替身：验证回滚吞掉的异常走 LogError</summary>
        private sealed class RecordingLogger : ILogger
        {
            public List<(LogLevel Level, string Message)> Entries { get; } = new();

            public IDisposable BeginScope<TState>(TState state)
                where TState : notnull
                => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
                => Entries.Add((logLevel, formatter(state, exception)));
        }

        /// <summary>把 RecordingLogger 包成 ILoggerFactory 的最小替身</summary>
        private sealed class WrappingLoggerFactory : ILoggerFactory
        {
            private readonly ILogger _logger;

            public WrappingLoggerFactory(ILogger logger)
            {
                _logger = logger;
            }

            public ILogger CreateLogger(string categoryName) => _logger;

            public void AddProvider(ILoggerProvider provider) { }

            public void Dispose() { }
        }
    }
}
