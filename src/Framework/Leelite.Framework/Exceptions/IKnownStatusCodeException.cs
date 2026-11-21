namespace Leelite.Framework.Exceptions
{
    /// <summary>
    /// 语义化异常标记：实现此接口的异常由 ExceptionMappingMiddleware 按其
    /// 声明的状态码短路响应（不裸 500）。模块自定义业务异常实现此接口即可
    /// 接入统一映射（如租户越权→403）。
    /// </summary>
    public interface IKnownStatusCodeException
    {
        /// <summary>HTTP 状态码（404/403/401 等语义化码）</summary>
        int StatusCode { get; }

        /// <summary>状态描述短语（如 "Tenant Violation"）</summary>
        string Title { get; }
    }
}
