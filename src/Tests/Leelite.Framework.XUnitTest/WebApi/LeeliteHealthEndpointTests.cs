#nullable enable
using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

using Xunit;

namespace Leelite.Framework.XUnitTest.WebApi
{
    /// <summary>
    /// MapLeeliteHealthEndpoints 单测（TestServer 最小管道）：/health/live 存活探针
    /// 不跑任何依赖检查（注册了失败检查也 200）；/health/ready 就绪探针按
    /// LeeliteHealthCheckTags.Ready（"database"）tag 过滤——失败数据库检查 503、
    /// process 等非就绪 tag 的失败检查不影响 503 判定。两探针显式匿名——兜底
    /// FallbackPolicy 要求未标注端点已认证，不豁免则编排探针得到 401。
    /// </summary>
    public class LeeliteHealthEndpointTests
    {
        /// <summary>永远失败的依赖检查（模拟数据库不可达）</summary>
        private sealed class FailingCheck : IHealthCheck
        {
            public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
                => Task.FromResult(HealthCheckResult.Unhealthy("dependency down"));
        }

        /// <summary>认证无结果的 handler：请求一律匿名，Challenge 落 401</summary>
        private sealed class TestAuthHandler
            : Microsoft.AspNetCore.Authentication.AuthenticationHandler<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions>
        {
            public TestAuthHandler(
                Microsoft.Extensions.Options.IOptionsMonitor<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions> options,
                Microsoft.Extensions.Logging.ILoggerFactory logger,
                System.Text.Encodings.Web.UrlEncoder encoder)
                : base(options, logger, encoder)
            {
            }

            protected override Task<Microsoft.AspNetCore.Authentication.AuthenticateResult> HandleAuthenticateAsync()
                => Task.FromResult(Microsoft.AspNetCore.Authentication.AuthenticateResult.NoResult());
        }

        /// <summary>
        /// 构建测试管道。registerFailingCheck：注册一个带 database tag 的失败检查；
        /// registerFailingProcessCheck：注册一个带 process tag 的失败检查
        ///（HealthChecksModule 的进程/内存检查形状——不属于就绪语义）
        /// </summary>
        private static WebApplication BuildApp(bool registerFailingCheck = false, bool registerFailingProcessCheck = false)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();

            var healthChecks = builder.Services.AddHealthChecks();

            if (registerFailingCheck)
            {
                healthChecks.AddCheck<FailingCheck>("failing-database", tags: new[] { LeeliteHealthCheckTags.Ready });
            }

            if (registerFailingProcessCheck)
            {
                healthChecks.AddCheck<FailingCheck>("failing-process", tags: new[] { "process" });
            }

            // 与框架 FallbackPolicy 同形状：未标注端点一律要求已认证。
            // 认证服务空注册 + 无结果 handler：授权失败走 Challenge 时需要
            // IAuthenticationService，否则反向用例会因缺服务抛异常而非 401
            builder.Services.AddAuthentication("TestScheme")
                .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TestAuthHandler>("TestScheme", _ => { });

            builder.Services.AddAuthorization(options =>
                options.FallbackPolicy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build());

            var app = builder.Build();

            app.UseAuthorization();

            app.MapLeeliteHealthEndpoints();

            // 反向探针：无 AllowAnonymous 豁免——若测试管道里兜底授权失效，
            // 下面「探针匿名可达」的断言就没有区分力
            app.MapGet("/protected-probe", () => "ok");

            return app;
        }

        [Fact]
        public async Task Anonymous_Liveness_Returns_200_Even_With_Failing_Checks()
        {
            await using var app = BuildApp(registerFailingCheck: true);
            await app.StartAsync();
            using var client = app.GetTestClient();

            using var response = await client.GetAsync("/health/live");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Healthy", (await response.Content.ReadAsStringAsync()).Trim());
        }

        [Fact]
        public async Task Anonymous_Ready_Returns_200_When_No_Checks_Registered()
        {
            await using var app = BuildApp();
            await app.StartAsync();
            using var client = app.GetTestClient();

            using var response = await client.GetAsync("/health/ready");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Anonymous_Ready_Returns_503_When_Database_Check_Fails()
        {
            await using var app = BuildApp(registerFailingCheck: true);
            await app.StartAsync();
            using var client = app.GetTestClient();

            using var response = await client.GetAsync("/health/ready");

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }

        [Fact]
        public async Task Ready_Ignores_Non_Ready_Tags_Failing_Checks()
        {
            // 就绪语义是「依赖可用」：process 等非就绪 tag 的检查失败（进程内存
            // 告警类）不进就绪判定——AppHost 从项目目录启动时 HealthChecksModule
            // 的激进内存阈值检查不会误伤编排探针
            await using var app = BuildApp(registerFailingProcessCheck: true);
            await app.StartAsync();
            using var client = app.GetTestClient();

            using var response = await client.GetAsync("/health/ready");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Fallback_Policy_Blocks_Endpoint_Without_Anonymous()
        {
            // 反向对照：兜底授权在测试管道里是生效的——未豁免端点 401，
            // 证明上面「探针匿名可达」不是授权失效的巧合
            await using var app = BuildApp();
            await app.StartAsync();
            using var client = app.GetTestClient();

            using var response = await client.GetAsync("/protected-probe");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }
}
