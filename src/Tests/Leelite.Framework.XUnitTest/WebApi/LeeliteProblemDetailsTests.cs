#nullable enable
using System;
using System.Collections.Generic;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;

using Leelite.Framework.Exceptions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace Leelite.Framework.XUnitTest.WebApi
{
    /// <summary>
    /// 生产环境未处理异常处理器单测（TestServer 最小管道，UseLeeliteWebCore 异常段
    /// 的同序形状）：未知异常 → 500 application/problem+json（Title 固定
    /// 「服务器内部错误」，不透出异常消息、类型名与堆栈，匿名端点抛出同样到达且
    /// 断言真的执行到了端点委托）；已知框架异常仍由其后的 UseExceptionMapping
    /// 先行短路，不进 ProblemDetails。
    /// </summary>
    public class LeeliteProblemDetailsTests
    {
        private static (WebApplication App, List<string> ExecutedHandlers) BuildApp()
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();

            builder.Services.AddAuthorization(options =>
                options.FallbackPolicy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build());

            var app = builder.Build();

            // 与 UseLeeliteWebCore 非 Development 分支同序：异常处理器先注册、
            // 已知异常映射后注册（中间件逆序冒泡——已知异常先被映射短路）
            app.UseLeeliteProblemDetails();
            app.UseExceptionMapping();

            app.UseAuthorization();

            var executedHandlers = new List<string>();

            // lambda 显式携带 HttpContext 参数（仅 throw 的无参 lambda 无法推断
            // 自然委托类型，编译器会去撞 RequestDelegate 重载）
            app.MapGet("/boom", (HttpContext _) =>
            {
                // 执行标记：证明端点委托真的运行了——若 AllowAnonymous 失效，
                // 授权中间件抛出的异常同样被捕获成 500 ProblemDetails，无此标记
                // 的 500 对「匿名可达」没有区分力
                executedHandlers.Add("boom");
                throw new InvalidOperationException("SECRET-DB-CONNECTION-STRING");
            }).AllowAnonymous();

            app.MapGet("/known", (HttpContext _) =>
            {
                executedHandlers.Add("known");
                throw new BusinessRuleException("biz rule violation");
            }).AllowAnonymous();

            return (app, executedHandlers);
        }

        [Fact]
        public async Task Anonymous_Unhandled_Exception_Returns_500_ProblemDetails_Without_Leaking_Message()
        {
            var (app, executedHandlers) = BuildApp();
            await using var _ = app;
            await app.StartAsync();
            using var client = app.GetTestClient();

            using var response = await client.GetAsync("/boom");
            var body = await response.Content.ReadAsStringAsync();

            // 端点委托确实执行（匿名可达，异常来自业务端点而非授权中间件）
            Assert.Contains("boom", executedHandlers);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);

            using var document = JsonDocument.Parse(body);
            Assert.Equal("服务器内部错误", document.RootElement.GetProperty("title").GetString());
            Assert.Equal(500, document.RootElement.GetProperty("status").GetInt32());

            // 响应体不泄露异常消息、异常类型名与堆栈（内部细节）
            Assert.DoesNotContain("SECRET-DB-CONNECTION-STRING", body);
            Assert.DoesNotContain("InvalidOperationException", body);
            Assert.DoesNotContain("at ", body);
        }

        [Fact]
        public async Task Known_Exception_Is_Short_Circuited_By_ExceptionMapping_Not_ProblemDetails()
        {
            var (app, executedHandlers) = BuildApp();
            await using var _ = app;
            await app.StartAsync();
            using var client = app.GetTestClient();

            using var response = await client.GetAsync("/known");

            // 端点执行（已知异常同样匿名可达）
            Assert.Contains("known", executedHandlers);

            // BusinessRuleException 契约 400，且不是 ProblemDetails 处理器的形状
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.NotEqual("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        }
    }
}
