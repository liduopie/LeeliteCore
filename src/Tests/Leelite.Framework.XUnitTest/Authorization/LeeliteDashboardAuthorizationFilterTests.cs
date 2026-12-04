using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

using Leelite.AspNetCore.Authorization;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Xunit;

namespace Leelite.Framework.XUnitTest.Authorization
{
    /// <summary>
    /// LeeliteDashboardAuthorizationFilter 面板判定单测：用测试认证 handler
    /// 构造 HttpContext（参照 MultiTenantResolutionTests 的夹具写法），
    /// 直接验证公开异步判定方法 IsAuthorizedAsync 的六种组合——
    /// 两个管理面 cookie scheme 依次 AuthenticateAsync，任一成功即取该
    /// principal；要求已认证；RequireAdminRole 时还要求 Admin 角色。
    /// </summary>
    public class LeeliteDashboardAuthorizationFilterTests
    {
        private const string IdentityAppScheme = "Identity.Application";
        private const string CookiesScheme = "Cookies";

        /// <summary>构造带指定角色、已认证的 principal（无角色传 null）</summary>
        private static AuthenticateResult AuthResult(string role)
        {
            var claims = role == null
                ? Array.Empty<Claim>()
                : new[] { new Claim(ClaimTypes.Role, role) };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));

            return AuthenticateResult.Success(
                new AuthenticationTicket(principal, "TestAuth"));
        }

        /// <summary>认证无结果——模拟该 scheme 无有效凭据的请求</summary>
        private static AuthenticateResult NoResult() => AuthenticateResult.NoResult();

        /// <summary>
        /// 构造挂接两个测试认证 scheme 的 HttpContext（不启动宿主，
        /// DefaultHttpContext + 手工 ServiceCollection）。
        /// </summary>
        private static HttpContext BuildHttpContext(
            AuthenticateResult identityAppResult,
            AuthenticateResult cookiesResult)
        {
            var services = new ServiceCollection();
            services.AddOptions();
            services.AddLogging();
            services.AddAuthentication()
                .AddScheme<TestAuthOptions, TestAuthHandler>(IdentityAppScheme, o => o.Result = identityAppResult)
                .AddScheme<TestAuthOptions, TestAuthHandler>(CookiesScheme, o => o.Result = cookiesResult);

            return new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        }

        private static Task<bool> AuthorizeAsync(HttpContext context, bool requireAdminRole)
            => LeeliteDashboardAuthorizationFilter.IsAuthorizedAsync(context, requireAdminRole, "Admin");

        [Fact]
        public async Task Unauthenticated_Request_Returns_False()
        {
            var context = BuildHttpContext(NoResult(), NoResult());

            Assert.False(await AuthorizeAsync(context, requireAdminRole: true));
        }

        [Fact]
        public async Task Admin_Via_IdentityApplication_Scheme_Returns_True()
        {
            var context = BuildHttpContext(AuthResult("Admin"), NoResult());

            Assert.True(await AuthorizeAsync(context, requireAdminRole: true));
        }

        [Fact]
        public async Task Admin_Via_Cookies_Scheme_Returns_True()
        {
            // 默认 scheme 是 Bearer，HttpContext.User 对 cookie 请求不带身份，
            // 第二个 scheme（Cookies）必须也能通过
            var context = BuildHttpContext(NoResult(), AuthResult("Admin"));

            Assert.True(await AuthorizeAsync(context, requireAdminRole: true));
        }

        [Fact]
        public async Task Authenticated_Non_Admin_When_Role_Required_Returns_False()
        {
            var context = BuildHttpContext(AuthResult("User"), NoResult());

            Assert.False(await AuthorizeAsync(context, requireAdminRole: true));
        }

        [Fact]
        public async Task Authenticated_Non_Admin_When_Role_Not_Required_Returns_True()
        {
            var context = BuildHttpContext(AuthResult("User"), NoResult());

            Assert.True(await AuthorizeAsync(context, requireAdminRole: false));
        }

        [Fact]
        public async Task Unauthenticated_Request_When_Role_Not_Required_Still_Returns_False()
        {
            var context = BuildHttpContext(NoResult(), NoResult());

            Assert.False(await AuthorizeAsync(context, requireAdminRole: false));
        }

        /// <summary>测试认证 scheme 配置：认证结果由测试直接给定</summary>
        private sealed class TestAuthOptions : AuthenticationSchemeOptions
        {
            public AuthenticateResult Result { get; set; } = AuthenticateResult.NoResult();
        }

        /// <summary>测试认证 handler：不做真实凭据校验，返回 Options.Result</summary>
        private sealed class TestAuthHandler : AuthenticationHandler<TestAuthOptions>
        {
            public TestAuthHandler(IOptionsMonitor<TestAuthOptions> options, ILoggerFactory logger, System.Text.Encodings.Web.UrlEncoder encoder)
                : base(options, logger, encoder)
            {
            }

            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
                => Task.FromResult(Options.Result);
        }
    }
}
