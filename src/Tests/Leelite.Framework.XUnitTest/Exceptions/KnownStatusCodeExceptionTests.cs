using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

using Leelite.Framework.Exceptions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

using Xunit;

namespace Leelite.Framework.XUnitTest.Exceptions
{
    /// <summary>
    /// 框架层语义化异常契约单测（原 Hub/Inquiry 各自的副本上提后的统一守护）：
    /// ① 状态码契约——BusinessRuleException 400 / ForbiddenAccessException 403；
    /// ② 经 ExceptionMappingMiddleware 的映射——两种异常分别短路响应为
    ///    400/403 的 JSON（title/status/message），不再裸 500。
    /// </summary>
    public class KnownStatusCodeExceptionTests
    {
        [Fact]
        public void BusinessRuleException_Has_400_Contract()
        {
            var ex = new BusinessRuleException("不能移动到自身之下。");

            Assert.Equal(400, ex.StatusCode);
            Assert.Equal("Business Rule Violation", ex.Title);
            Assert.Equal("不能移动到自身之下。", ex.Message);
        }

        [Fact]
        public void ForbiddenAccessException_Has_403_Contract()
        {
            var ex = new ForbiddenAccessException("供应商资质未审核。");

            Assert.Equal(403, ex.StatusCode);
            Assert.Equal("Forbidden", ex.Title);
            Assert.Equal("供应商资质未审核。", ex.Message);
        }

        [Fact]
        public async Task Middleware_Maps_BusinessRuleException_To_400_Json()
        {
            var (status, body) = await InvokeMiddlewareAsync(
                _ => throw new BusinessRuleException("bad-input"));

            Assert.Equal(400, status);
            using var doc = JsonDocument.Parse(body);
            Assert.Equal("Business Rule Violation", doc.RootElement.GetProperty("title").GetString());
            Assert.Equal(400, doc.RootElement.GetProperty("status").GetInt32());
            Assert.Equal("bad-input", doc.RootElement.GetProperty("message").GetString());
        }

        [Fact]
        public async Task Middleware_Maps_ForbiddenAccessException_To_403_Json()
        {
            var (status, body) = await InvokeMiddlewareAsync(
                _ => throw new ForbiddenAccessException("no-permission"));

            Assert.Equal(403, status);
            using var doc = JsonDocument.Parse(body);
            Assert.Equal("Forbidden", doc.RootElement.GetProperty("title").GetString());
            Assert.Equal(403, doc.RootElement.GetProperty("status").GetInt32());
            Assert.Equal("no-permission", doc.RootElement.GetProperty("message").GetString());
        }

        [Fact]
        public async Task Middleware_Lets_Unknown_Exception_Pass_Through()
        {
            // 未知异常不被吞——rethrow 交给后续管线（开发异常页/生产 handler）
            await Assert.ThrowsAsync<ApplicationException>(() =>
                InvokeMiddlewareAsync(_ => throw new ApplicationException("unknown")));
        }

        /// <summary>
        /// 直接构造被测中间件（inner delegate 按用例给定），跑完 InvokeAsync
        /// 返回响应状态码与 body 文本（参照 Dashboard 授权过滤器的
        /// DefaultHttpContext 手工构造方式，不启动宿主）。
        /// </summary>
        private static async Task<(int Status, string Body)> InvokeMiddlewareAsync(
            RequestDelegate inner)
        {
            var middleware = new ExceptionMappingMiddleware(inner);
            var context = new DefaultHttpContext();
            context.Response.Body = new MemoryStream();

            await middleware.InvokeAsync(context);

            context.Response.Body.Seek(0, SeekOrigin.Begin);
            using var reader = new StreamReader(context.Response.Body);
            return (context.Response.StatusCode, await reader.ReadToEndAsync());
        }
    }
}
