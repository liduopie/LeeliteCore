using System;

namespace Leelite.Framework.Exceptions
{
    /// <summary>
    /// 禁止访问异常（403）：账号存在但业务门禁不通过（如资质未审核），
    /// 区别于 UnauthorizedAccessException（未认证/账号不存在 → 401）。
    /// 实现 IKnownStatusCodeException 自声明状态码，ExceptionMappingMiddleware
    /// 按声明映射 403。
    /// </summary>
    public class ForbiddenAccessException : Exception, IKnownStatusCodeException
    {
        public int StatusCode => 403;

        public string Title => "Forbidden";

        public ForbiddenAccessException(string message) : base(message)
        {
        }
    }
}
