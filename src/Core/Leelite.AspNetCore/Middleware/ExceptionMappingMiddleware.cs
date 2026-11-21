using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;

using Leelite.Framework.Exceptions;

using Microsoft.AspNetCore.Http;

namespace Microsoft.AspNetCore.Builder
{
    /// <summary>
    /// 已知异常 → 语义化状态码映射：框架层约定异常（KeyNotFoundException、
    /// UnauthorizedAccessException 及实现 IKnownStatusCodeException 的模块
    /// 自定义异常）不再裸 500，直接短路返回 JSON；未知异常 rethrow 交给
    /// 后续管线（开发环境异常页 / 生产 UseExceptionHandler）。
    /// </summary>
    public class ExceptionMappingMiddleware
    {
        private readonly RequestDelegate _next;

        public ExceptionMappingMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex) when (IsKnown(ex))
            {
                var (status, title) = Map(ex);
                context.Response.StatusCode = status;
                context.Response.ContentType = "application/json; charset=utf-8";

                await context.Response.WriteAsync(JsonSerializer.Serialize(new
                {
                    title,
                    status,
                    message = ex.Message,
                }));
            }
        }

        private static bool IsKnown(Exception ex)
            => ex is KeyNotFoundException
                or UnauthorizedAccessException
                or IKnownStatusCodeException;

        private static (int Status, string Title) Map(Exception ex) => ex switch
        {
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Not Found"),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            IKnownStatusCodeException known => (known.StatusCode, known.Title),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error"),
        };
    }

    public static class ExceptionMappingApplicationBuilderExtensions
    {
        /// <summary>
        /// 已知异常语义化映射。放在管线最前（开发异常页之前），
        /// 仅短路已知类型，未知异常正常进入后续异常处理。
        /// </summary>
        public static IApplicationBuilder UseExceptionMapping(this IApplicationBuilder app)
        {
            return app.UseMiddleware<ExceptionMappingMiddleware>();
        }
    }
}
