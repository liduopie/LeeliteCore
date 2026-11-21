using System;

using Leelite.Framework.Exceptions;

namespace Leelite.Modules.MultiTenant.MultiTenant
{
    /// <summary>
    /// 租户越权异常：写入强制管线（新增/修改/删除实体租户与当前租户不匹配、
    /// 无租户上下文写入）抛出。实现 IKnownStatusCodeException——
    /// 异常映射中间件将其转 403 语义化响应。
    /// </summary>
    public class TenantViolationException : InvalidOperationException, IKnownStatusCodeException
    {
        public TenantViolationException(string message) : base(message)
        {
        }

        public int StatusCode => 403;

        public string Title => "Tenant Violation";
    }
}
