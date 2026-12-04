using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.Tasks;

using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.AspNetCore.Extensions;
using Finbuckle.MultiTenant.Extensions;

using Leelite.Modules.MultiTenant.Authentication;
using Leelite.Modules.MultiTenant.Contexts;
using Leelite.Modules.MultiTenant.Models.TenantAgg;
using Leelite.Modules.MultiTenant.Models.TenantUserAgg;
using Leelite.Modules.MultiTenant.MultiTenant;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Xunit;

namespace Leelite.Framework.XUnitTest.MultiTenant
{
    /// <summary>
    /// 租户上下文与认证身份绑定单测：
    /// 1. ResolveCurrentTenant 决策方法——Bearer 身份的租户强制取自令牌
    ///    租户声明（请求头/ApiKey 解析结果被忽略，声明解析不到写 null），
    ///    匿名请求沿用 Finbuckle 解析结果。
    /// 2. MultiTenantStore——GetAsync/GetByIdentifierAsync 过滤禁用与已删租户
    ///    （禁用租户不能被任何策略解析到；InMemory provider 验证）。
    /// 3. IMultiTenantStore&lt;TenantInfo&gt; 的 DI 注册——中间件 Bearer 路径
    ///    按声明查租户依赖此注册可解析。
    /// 4. 声明类型契约——TenantTokenService 签发的令牌确实含有
    ///    TenantAuthDefaults.TenantClaimType 声明（签发 ↔ 解析两侧一致）。
    /// 5. 管道级（Microsoft.AspNetCore.TestHost）——真实中间件管道验证
    ///    UseMultiTenantCore 的租户绑定：holder / Finbuckle accessor /
    ///    GetTenantInfo 三处一致（含伪造头防护、禁用租户 fail-closed、
    ///    Finbuckle 上下文同步回写 Items 与 accessor 指向同一上下文）。
    /// </summary>
    public class MultiTenantResolutionTests
    {
        #region ResolveCurrentTenant（最终租户决策）

        [Fact]
        public void Bearer_With_Resolved_Claim_Wins_Over_Header_Resolution()
        {
            // 攻击场景：持 A 租户令牌 + X-Tenant-Id: B 请求头——必须用声明租户
            var claimed = Info("tenant-a");
            var headerResolved = Info("tenant-b");

            var current = MultiTenantExtensions.ResolveCurrentTenant(true, claimed, headerResolved);

            Assert.Same(claimed, current);
        }

        [Fact]
        public void Bearer_With_Resolved_Claim_Keeps_Claimed_Tenant_Even_When_Pipeline_Null()
        {
            var claimed = Info("tenant-a");

            var current = MultiTenantExtensions.ResolveCurrentTenant(true, claimed, null);

            Assert.Same(claimed, current);
        }

        [Fact]
        public void Bearer_With_Null_Claimed_Tenant_Clears_Tenant()
        {
            // 声明缺失/空串与解析不到（如租户被禁用）在中间件调用点已归并为
            // claimedTenant = null，纯函数层两场景不可区分，合并守护一个：
            // claimedTenant 为 null 时绝不回退到请求头解析结果，写 null。
            // 「声明缺失时中间件不查存储」的独特语义由管道级用例
            // Pipeline_Bearer_Without_Claim_Clears_Tenant_Everywhere 守护。
            var headerResolved = Info("tenant-b");

            Assert.Null(MultiTenantExtensions.ResolveCurrentTenant(true, null, headerResolved));
        }

        [Fact]
        public void No_Bearer_Uses_Finbuckle_Resolved_Tenant()
        {
            // 匿名/ApiKey/纯请求头请求：保持原语义，用 Finbuckle 解析结果
            var resolved = Info("tenant-b");

            var current = MultiTenantExtensions.ResolveCurrentTenant(false, null, resolved);

            Assert.Same(resolved, current);
        }

        [Fact]
        public void No_Bearer_With_No_Resolution_Clears_Tenant()
        {
            Assert.Null(MultiTenantExtensions.ResolveCurrentTenant(false, null, null));
        }

        /// <summary>Finbuckle TenantInfo fixture（按 identifier 构造）</summary>
        private static TenantInfo Info(string identifier)
        {
            return new TenantInfo
            {
                Id = identifier + "-id",
                Identifier = identifier,
                Name = identifier + "-title",
            };
        }

        #endregion

        #region MultiTenantStore 启用/未删除过滤

        [Fact]
        public async Task GetAsync_Returns_Enabled_Tenant()
        {
            var context = await SeedAsync(Row("t-enabled", "enabled"));
            try
            {
                var store = CreateStore(context);

                var tenant = await store.GetAsync("t-enabled");

                Assert.NotNull(tenant);
                Assert.Equal("enabled", tenant.Identifier);
            }
            finally
            {
                await context.DisposeAsync();
            }
        }

        [Fact]
        public async Task GetAsync_Filters_Disabled_Tenant()
        {
            var context = await SeedAsync(Row("t-disabled", "disabled", enabled: false));
            try
            {
                var store = CreateStore(context);

                Assert.Null(await store.GetAsync("t-disabled"));
            }
            finally
            {
                await context.DisposeAsync();
            }
        }

        [Fact]
        public async Task GetAsync_Filters_Deleted_Tenant()
        {
            var context = await SeedAsync(Row("t-deleted", "deleted", deleted: true));
            try
            {
                var store = CreateStore(context);

                Assert.Null(await store.GetAsync("t-deleted"));
            }
            finally
            {
                await context.DisposeAsync();
            }
        }

        [Fact]
        public async Task GetByIdentifierAsync_Returns_Enabled_Tenant_By_Name()
        {
            var context = await SeedAsync(Row("t-ok", "byname"));
            try
            {
                var store = CreateStore(context);

                var tenant = await store.GetByIdentifierAsync("byname");

                Assert.NotNull(tenant);
                Assert.Equal("t-ok", tenant.Id);
            }
            finally
            {
                await context.DisposeAsync();
            }
        }

        [Fact]
        public async Task GetByIdentifierAsync_Returns_Enabled_Tenant_By_ApiKeyHash()
        {
            var context = await SeedAsync(Row("t-key", "withkey", apiKeyHash: "abc123"));
            try
            {
                var store = CreateStore(context);

                var tenant = await store.GetByIdentifierAsync("abc123");

                Assert.NotNull(tenant);
                Assert.Equal("t-key", tenant.Id);
            }
            finally
            {
                await context.DisposeAsync();
            }
        }

        [Fact]
        public async Task GetByIdentifierAsync_Filters_Disabled_Tenant_By_Name()
        {
            var context = await SeedAsync(Row("t-off", "offname", enabled: false));
            try
            {
                var store = CreateStore(context);

                Assert.Null(await store.GetByIdentifierAsync("offname"));
            }
            finally
            {
                await context.DisposeAsync();
            }
        }

        [Fact]
        public async Task GetByIdentifierAsync_Filters_Disabled_Tenant_By_ApiKeyHash()
        {
            // 禁用租户即使 ApiKey 仍在使用，也不能被解析到（有意的行为变更）
            var context = await SeedAsync(Row("t-off-key", "offkey", enabled: false, apiKeyHash: "deadkey"));
            try
            {
                var store = CreateStore(context);

                Assert.Null(await store.GetByIdentifierAsync("deadkey"));
            }
            finally
            {
                await context.DisposeAsync();
            }
        }

        [Fact]
        public async Task GetByIdentifierAsync_Filters_Deleted_Tenant_By_ApiKeyHash()
        {
            var context = await SeedAsync(Row("t-del-key", "delkey", deleted: true, apiKeyHash: "delkey-hash"));
            try
            {
                var store = CreateStore(context);

                Assert.Null(await store.GetByIdentifierAsync("delkey-hash"));
            }
            finally
            {
                await context.DisposeAsync();
            }
        }

        #endregion

        #region DI 注册（中间件 Bearer 路径依赖）

        [Fact]
        public void MultiTenant_Store_Is_Resolvable_From_Dependency_Injection()
        {
            var services = new ServiceCollection();
            services.AddMultiTenant<TenantInfo>()
                .WithStore<MultiTenantStore>(ServiceLifetime.Scoped);

            using var provider = services.BuildServiceProvider();

            Assert.NotNull(provider.GetService<IMultiTenantStore<TenantInfo>>());
        }

        #endregion

        #region 声明类型契约（签发 ↔ 解析一致）

        [Fact]
        public void TenantTokenService_Issues_Tenant_Claim_With_Contract_Constant()
        {
            // 守护签发与解析两侧使用同一声明类型常量：任一侧漂移都会让
            // Bearer 路径静默解析不到租户（fail-closed 写 null）
            var service = new TenantTokenService(Options.Create(new TenantJwtOptions()));
            var user = new TenantUser { Id = 42, UserName = "alice", TenantId = "tenant-a-id" };

            var (accessToken, _) = service.CreateAccessToken(user, "tenant-a");

            var claims = new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims;
            var tenantClaim = Assert.Single(claims, c => c.Type == TenantAuthDefaults.TenantClaimType);

            Assert.Equal("tenant-a", tenantClaim.Value);
        }

        #endregion

        #region 管道级测试（TestHost + 被测中间件 UseMultiTenantCore）

        [Fact]
        public async Task Pipeline_Bearer_Tenant_Wins_Over_Forged_Header()
        {
            // 攻击场景端到端：A 租户令牌 + 伪造 X-Tenant-Id: B 头——
            // holder / accessor / GetTenantInfo 三处一致指向 A，IsResolved 为 true
            SeedTenant("tenant-a");
            SeedTenant("tenant-b");
            try
            {
                var probe = await RunPipelineAsync(SuccessAuthOptions("tenant-a"), ("X-Tenant-Id", "tenant-b"));

                Assert.Equal("tenant-a", probe.HolderCurrent?.Identifier);
                Assert.Same(probe.HolderCurrent, probe.AccessorTenantInfo);
                Assert.Same(probe.AccessorTenantInfo, probe.GetTenantInfoResult);
                Assert.True(probe.IsResolved);
            }
            finally { ClearSeed(); }
        }

        [Fact]
        public async Task Pipeline_Bearer_Unresolvable_Claim_Clears_Tenant_Everywhere()
        {
            // 声明指向存储查不到的租户（如禁用/已删）：三处均为 null、
            // IsResolved 为 false，且 Items 与 accessor 指向同一个
            // TenantInfo 为 null 的 Finbuckle 上下文（单一真相源）
            SeedTenant("tenant-b");
            try
            {
                var probe = await RunPipelineAsync(SuccessAuthOptions("disabled-tenant"), ("X-Tenant-Id", "tenant-b"));

                Assert.Null(probe.HolderCurrent);
                Assert.Null(probe.AccessorTenantInfo);
                Assert.Null(probe.GetTenantInfoResult);
                Assert.False(probe.IsResolved);
                Assert.Same(probe.AccessorContext, probe.ItemsContext);
                Assert.Null(probe.ItemsContext?.TenantInfo);
            }
            finally { ClearSeed(); }
        }

        [Fact]
        public async Task Pipeline_No_Bearer_Uses_Header_Resolution()
        {
            // 无令牌（scheme 返回 NoResult）：三处都是请求头解析出的租户，
            // 保持 Finbuckle 原语义
            SeedTenant("tenant-b");
            try
            {
                var probe = await RunPipelineAsync(NoResultAuthOptions(), ("X-Tenant-Id", "tenant-b"));

                Assert.Equal("tenant-b", probe.HolderCurrent?.Identifier);
                Assert.Same(probe.HolderCurrent, probe.AccessorTenantInfo);
                Assert.Same(probe.AccessorTenantInfo, probe.GetTenantInfoResult);
                Assert.True(probe.IsResolved);
            }
            finally { ClearSeed(); }
        }

        [Fact]
        public async Task Pipeline_Bearer_Without_Header_Uses_Claimed_Tenant()
        {
            // 令牌有效但请求不带 X-Tenant-Id：三处都是声明租户
            //（证明结果不依赖请求头解析的顺序）
            SeedTenant("tenant-a");
            try
            {
                var probe = await RunPipelineAsync(SuccessAuthOptions("tenant-a"), header: null);

                Assert.Equal("tenant-a", probe.HolderCurrent?.Identifier);
                Assert.Same(probe.HolderCurrent, probe.AccessorTenantInfo);
                Assert.Same(probe.AccessorTenantInfo, probe.GetTenantInfoResult);
                Assert.True(probe.IsResolved);

                // 本例的租户值无法区分「同步过」与「没同步」——Finbuckle 的
                // ClaimStrategy 自己也能解析到声明租户（同一实例）。以
                // StrategyInfo 区分：策略解析出的上下文带非空 StrategyInfo，
                // 而中间件 SetTenantInfo 写入的上下文该字段为 null
                Assert.Null(probe.AccessorContext?.StrategyInfo);
                Assert.Same(probe.AccessorContext, probe.ItemsContext);
            }
            finally { ClearSeed(); }
        }

        [Fact]
        public async Task Pipeline_Bearer_Without_Claim_Clears_Tenant_Everywhere()
        {
            // scheme 认证成功但 principal 无 tenant_id 声明：fail-closed 写
            // null（纯函数层「声明缺失」与「解析不到」已归并为同一入参，
            // 此独特语义在本管道级用例守护）
            SeedTenant("tenant-b");
            try
            {
                var probe = await RunPipelineAsync(SuccessAuthOptions(claim: null), ("X-Tenant-Id", "tenant-b"));

                Assert.Null(probe.HolderCurrent);
                Assert.Null(probe.AccessorTenantInfo);
                Assert.Null(probe.GetTenantInfoResult);
                Assert.False(probe.IsResolved);
            }
            finally { ClearSeed(); }
        }

        #endregion

        // —— fixture 构建 ——

        /// <summary>构造租户行（Name 唯一标识，ApiKeyHash 供 ApiKey 策略匹配）</summary>
        private static Tenant Row(string id, string name, bool enabled = true, bool deleted = false, string apiKeyHash = null)
        {
            return new Tenant
            {
                Id = id,
                Name = name,
                Title = name + "-title",
                IsEnabled = enabled,
                IsDeleted = deleted,
                ApiKeyHash = apiKeyHash,
            };
        }

        /// <summary>以 InMemory provider 播种 MultiTenantContext（透明加密无 provider 时退化为恒等转换，不影响本测试）</summary>
        private static async Task<MultiTenantContext> SeedAsync(params Tenant[] tenants)
        {
            var options = new DbContextOptionsBuilder<MultiTenantContext>()
                .UseInMemoryDatabase("multitenant-resolution-" + Guid.NewGuid().ToString("N"))
                .Options;
            var context = new MultiTenantContext(options, new TenantInfoHolder());

            context.Tenants.AddRange(tenants);
            await context.SaveChangesAsync();

            return context;
        }

        /// <summary>
        /// 构造被测 Store：单例注册播种好的 Context——Store 每次调用会创建
        /// 子 scope 解析 Context，单例注册避免 scope dispose 释放共享实例。
        /// </summary>
        private static MultiTenantStore CreateStore(MultiTenantContext context)
        {
            var services = new ServiceCollection();
            services.AddSingleton(context);

            return new MultiTenantStore(services.BuildServiceProvider());
        }

        // 本段起启用 nullable 注释上下文（管道 fixture 的可空标注需要）；
        // 测试项目整体 nullable 关闭，段末 #nullable restore 不影响存量代码
#nullable enable
        // —— 管道级测试 fixture（TestHost + 被测中间件）——

        /// <summary>测试认证 scheme 配置：认证结果由测试直接给定</summary>
        private sealed class TestAuthOptions : AuthenticationSchemeOptions
        {
            /// <summary>handler 原样返回的结果（Success/NoResult/Fail 均可构造）</summary>
            public AuthenticateResult Result { get; set; } = AuthenticateResult.NoResult();
        }

        /// <summary>测试认证 handler：不做真实令牌校验，返回 Options.Result</summary>
        private sealed class TestAuthHandler : AuthenticationHandler<TestAuthOptions>
        {
            public TestAuthHandler(IOptionsMonitor<TestAuthOptions> options, ILoggerFactory logger, UrlEncoder encoder)
                : base(options, logger, encoder)
            {
            }

            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
                => Task.FromResult(Options.Result);
        }

        /// <summary>
        /// 可控 store：按 identifier 字典解析（GetAsync/GetByIdentifierAsync 同键）。
        /// 查不到即返回 null——模拟禁用/已删租户被过滤（真实过滤逻辑已由
        /// MultiTenantStore 过滤用例守护，此处只负责中间件的解析编排）。
        /// </summary>
        private sealed class TestTenantStore : IMultiTenantStore<TenantInfo>
        {
            /// <summary>
            /// 种子字典。xUnit 同一测试类内用例串行执行，
            /// 各用例在构建管道前播种、finally 清空的窗口是安全的。
            /// </summary>
            public static readonly Dictionary<string, TenantInfo> Seed = new();

            public Task<TenantInfo?> GetAsync(string id)
                => Task.FromResult(Seed.TryGetValue(id, out var tenant) ? tenant : null);

            public Task<TenantInfo?> GetByIdentifierAsync(string identifier)
                => Task.FromResult(Seed.TryGetValue(identifier, out var tenant) ? tenant : null);

            public Task<IEnumerable<TenantInfo>> GetAllAsync()
                => Task.FromResult(Seed.Values.AsEnumerable());

            public Task<IEnumerable<TenantInfo>> GetAllAsync(int take, int skip)
                => Task.FromResult(Seed.Values.Take(take).Skip(skip));

            public Task<bool> AddAsync(TenantInfo tenantInfo) => throw new NotSupportedException();
            public Task<bool> UpdateAsync(TenantInfo tenantInfo) => throw new NotSupportedException();
            public Task<bool> RemoveAsync(string identifier) => throw new NotSupportedException();
        }

        /// <summary>探针捕获结果：请求走完被测中间件后各读取途径的租户视图</summary>
        private sealed class ProbeResult
        {
            public ITenantInfo? HolderCurrent { get; set; }
            public ITenantInfo? AccessorTenantInfo { get; set; }
            /// <summary>accessor 读到的 Finbuckle 上下文</summary>
            public IMultiTenantContext? AccessorContext { get; set; }
            /// <summary>HttpContext.Items[typeof(IMultiTenantContext)] 里的上下文</summary>
            public IMultiTenantContext? ItemsContext { get; set; }
            public TenantInfo? GetTenantInfoResult { get; set; }
            public bool IsResolved => AccessorContext?.IsResolved ?? false;
        }

        /// <summary>
        /// 构造 TenantBearer scheme 的认证成功结果，principal 声明可控。
        /// claim 传 null 表示认证成功但无租户声明。
        /// </summary>
        private static TestAuthOptions SuccessAuthOptions(string? claim)
        {
            var claims = claim == null
                ? Array.Empty<Claim>()
                : new[] { new Claim(TenantAuthDefaults.TenantClaimType, claim) };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));

            return new TestAuthOptions
            {
                Result = AuthenticateResult.Success(
                    new AuthenticationTicket(principal, TenantAuthDefaults.SchemeName)),
            };
        }

        /// <summary>构造认证无结果（NoResult）的 scheme 配置——模拟无令牌请求</summary>
        private static TestAuthOptions NoResultAuthOptions()
            => new TestAuthOptions { Result = AuthenticateResult.NoResult() };

        /// <summary>播种一个租户（identifier 为主键与解析键）</summary>
        private static void SeedTenant(string identifier)
        {
            TestTenantStore.Seed[identifier] = Info(identifier);
        }

        private static void ClearSeed() => TestTenantStore.Seed.Clear();

        /// <summary>
        /// 构建最小管道并发一次请求：UseAuthentication → UseMultiTenantCore（被测）
        /// → 探针捕获。与 AddMultiTenantCore 的 Finbuckle 注册对齐
        ///（真实 MultiTenantStore/ApiKey 策略依赖 Npgsql DbContext，此处以
        /// TestTenantStore + Header/Claim 策略最小化）。
        /// </summary>
        /// <param name="authOptions">TenantBearer scheme 的测试认证配置</param>
        /// <param name="header">单条请求头（identifier, value），可为 null</param>
        private static async Task<ProbeResult> RunPipelineAsync(TestAuthOptions authOptions, (string identifier, string value)? header)
        {
            var probe = new ProbeResult();

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();

            builder.Services.AddMultiTenant<TenantInfo>()
                .WithStore<TestTenantStore>(ServiceLifetime.Scoped)
                .WithHeaderStrategy("X-Tenant-Id")
                .WithClaimStrategy(TenantAuthDefaults.TenantClaimType);
            builder.Services.AddScoped<TenantInfoHolder>();
            builder.Services.AddAuthentication()
                .AddScheme<TestAuthOptions, TestAuthHandler>(TenantAuthDefaults.SchemeName, o => o.Result = authOptions.Result);

            // await using：每例一套独立 host 容器，用完即释放
            await using var app = builder.Build();
            app.UseAuthentication();
            app.UseMultiTenantCore();
            app.Run(context =>
            {
                var holder = context.RequestServices.GetRequiredService<TenantInfoHolder>();
                var accessor = context.RequestServices.GetRequiredService<IMultiTenantContextAccessor>();

                probe.HolderCurrent = holder.Current;
                probe.AccessorContext = accessor.MultiTenantContext;
                probe.AccessorTenantInfo = accessor.MultiTenantContext?.TenantInfo;
                probe.ItemsContext = context.Items[typeof(IMultiTenantContext)] as IMultiTenantContext;
                probe.GetTenantInfoResult = context.GetTenantInfo<TenantInfo>();
                return Task.CompletedTask;
            });

            try
            {
                // StartAsync 一并纳入 try：启动失败时同样走到 finally 释放
                await app.StartAsync();

                using var message = new HttpRequestMessage(HttpMethod.Get, "/");
                if (header != null)
                    message.Headers.Add(header.Value.identifier, header.Value.value);
                using var client = app.GetTestClient();
                await client.SendAsync(message);
            }
            finally
            {
                await app.StopAsync();
            }

            return probe;
        }
#nullable restore
    }
}
