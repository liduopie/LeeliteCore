using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace Leelite.Framework.XUnitTest.Authentication
{
    /// <summary>
    /// AddLeeliteApiHostAuth 装配单测（TestServer 最小管道，参照
    /// MultiTenantResolutionTests 的管道夹具写法）：API 宿主无登录页语义，
    /// "Identity.Application" 与 "Cookies" 两个 scheme 的登录/拒绝重定向
    /// 都压平为 401/403（现状宿主 Startup 只压平了后者，前者默认 302）。
    /// 匿名访问受保护端点必须得到 401 而不是 302；已认证但角色不足得到 403。
    /// </summary>
    public class ApiHostAuthTests
    {
        private const string IdentityAppScheme = "Identity.Application";
        private const string CookiesScheme = "Cookies";

        /// <summary>构建测试管道：AddLeeliteApiHostAuth + 同形状 FallbackPolicy/角色策略 + 探针端点</summary>
        private static WebApplication BuildApp()
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();

            builder.Services.AddLeeliteApiHostAuth();

            // 与框架 AddLeeliteAuthorization 相同形状的兜底/角色策略
            //（不依赖 HostManager，测试管道内独立注册）
            builder.Services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder(
                        IdentityAppScheme,
                        CookieAuthenticationDefaults.AuthenticationScheme)
                    .RequireAuthenticatedUser()
                    .Build();

                options.AddPolicy("AdminOnly", policy => policy
                    .AddAuthenticationSchemes(IdentityAppScheme, CookieAuthenticationDefaults.AuthenticationScheme)
                    .RequireAuthenticatedUser()
                    .RequireRole("Admin"));
            });

            var app = builder.Build();

            app.UseAuthentication();
            app.UseAuthorization();

            // 受 FallbackPolicy 保护的探针（无显式标注）
            app.MapGet("/probe", () => Results.Ok("ok"));

            // 要求 Admin 角色的探针
            app.MapGet("/admin", () => Results.Ok("admin"))
                .RequireAuthorization("AdminOnly");

            // 签发 Cookies scheme 登录 cookie 的探针（匿名可访问，角色为 User）
            app.MapGet("/signin", async (HttpContext context) =>
            {
                var principal = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.Role, "User") }, CookiesScheme));
                await context.SignInAsync(CookiesScheme, principal);
                return Results.Ok("signed-in");
            }).AllowAnonymous();

            return app;
        }

        /// <summary>从 Set-Cookie 头提取 cookie 名值对（"; " 前第一段）</summary>
        private static string ExtractCookie(HttpResponseMessage response)
        {
            var setCookie = Assert.Single(
                response.Headers.GetValues("Set-Cookie"),
                v => v.StartsWith(".AspNetCore."));

            return setCookie.Split(';').First().Trim();
        }

        [Fact]
        public async Task Anonymous_Request_Returns_401_Not_302_Redirect()
        {
            await using var app = BuildApp();
            await app.StartAsync();

            using var client = app.GetTestClient();
            using var response = await client.GetAsync("/probe");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            // 压平语义的关键点：绝不 302 跳登录页
            Assert.Null(response.Headers.Location);
        }

        [Fact]
        public async Task Authenticated_But_Role_Denied_Returns_403_Not_302()
        {
            await using var app = BuildApp();
            await app.StartAsync();

            using var client = app.GetTestClient();

            // 签发 Cookies scheme 的登录 cookie（User 角色，非 Admin）
            using var signinResponse = await client.GetAsync("/signin");
            Assert.Equal(HttpStatusCode.OK, signinResponse.StatusCode);
            var cookie = ExtractCookie(signinResponse);

            using var request = new HttpRequestMessage(HttpMethod.Get, "/admin");
            request.Headers.Add("Cookie", cookie);
            using var response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            // 已认证但被拒：压平为 403，不跳转
            Assert.Null(response.Headers.Location);
        }

        [Fact]
        public async Task Signed_In_User_Passes_Fallback_Protected_Endpoint()
        {
            // 正向对照：cookie 身份确实能过 FallbackPolicy（401 断言不是空放）
            await using var app = BuildApp();
            await app.StartAsync();

            using var client = app.GetTestClient();

            using var signinResponse = await client.GetAsync("/signin");
            var cookie = ExtractCookie(signinResponse);

            using var request = new HttpRequestMessage(HttpMethod.Get, "/probe");
            request.Headers.Add("Cookie", cookie);
            using var response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}
