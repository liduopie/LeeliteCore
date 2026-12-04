using System;

using Leelite.Framework.Exceptions;
using Leelite.Framework.Models.Audit;

using Microsoft.AspNetCore.Http;

#nullable enable

namespace Leelite.AspNetCore.CurrentUser
{
    /// <summary>
    /// ICurrentUser 默认实现：IHttpContextAccessor 驱动；Id/用户名解析经
    /// UserClaimResolver（与 AuditSaveChangesInterceptor 共用，全仓唯一）。
    /// 类名刻意避开命名空间末节（CurrentUser），消费方无需全限定。
    /// </summary>
    public class HttpCurrentUser : ICurrentUser
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public HttpCurrentUser(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        /// <inheritdoc/>
        public bool IsAuthenticated
            => UserClaimResolver.IsAuthenticated(_httpContextAccessor.HttpContext?.User);

        /// <inheritdoc/>
        public string? UserId
        {
            get
            {
                var user = _httpContextAccessor.HttpContext?.User;

                if (!UserClaimResolver.IsAuthenticated(user))
                    return null;

                var raw = UserClaimResolver.ResolveRawUserId(user!);

                return string.IsNullOrEmpty(raw) ? null : raw;
            }
        }

        /// <inheritdoc/>
        public string? UserName
        {
            get
            {
                var user = _httpContextAccessor.HttpContext?.User;

                if (!UserClaimResolver.IsAuthenticated(user))
                    return null;

                var name = UserClaimResolver.ResolveUserName(user!);

                return string.IsNullOrEmpty(name) ? null : name;
            }
        }

        /// <inheritdoc/>
        public long UserIdAsLong
        {
            get
            {
                var raw = UserId
                    ?? throw new ForbiddenAccessException("当前请求没有可解析的用户 Id（未认证或缺少 uid/NameIdentifier 声明）。");

                if (!long.TryParse(raw, out var userId))
                    throw new ForbiddenAccessException($"当前用户 Id \"{raw}\" 不是有效的数值主键。");

                return userId;
            }
        }

        /// <inheritdoc/>
        public bool IsInRole(string role)
        {
            var user = _httpContextAccessor.HttpContext?.User;

            return UserClaimResolver.IsAuthenticated(user) && user!.IsInRole(role);
        }
    }
}
