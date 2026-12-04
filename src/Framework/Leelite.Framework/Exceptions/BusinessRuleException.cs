using System;

namespace Leelite.Framework.Exceptions
{
    /// <summary>
    /// 业务规则异常（400）：违反聚合不变量/业务门禁时抛出，经
    /// ExceptionMappingMiddleware 映射为 400，Message 作为 ProblemDetails
    /// detail 返回调用方。
    /// </summary>
    public class BusinessRuleException : Exception, IKnownStatusCodeException
    {
        public int StatusCode => 400;

        public string Title => "Business Rule Violation";

        public BusinessRuleException(string message) : base(message)
        {
        }
    }
}
