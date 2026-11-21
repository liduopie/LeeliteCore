using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Framework.Models.Audit;

using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Framework.EntityFramework.Interceptors
{
    /// <summary>
    /// 审计戳自动填充：新增实体填 CreationTime/CreatorId/Creator，修改实体填
    /// LastModificationTime/LastModifierId/Modifier。仅空值时填充（手工赋值
    /// 优先）。用户身份来自当前 HTTP 用户（uid 声明 / NameIdentifier / Name）；
    /// 无请求上下文（后台任务）时不填身份只填时间。
    /// </summary>
    public class AuditSaveChangesInterceptor : SaveChangesInterceptor
    {
        private readonly IHttpContextAccessor? _httpContextAccessor;

        public AuditSaveChangesInterceptor(IHttpContextAccessor? httpContextAccessor = null)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            if (eventData.Context != null)
            {
                FillAudit(eventData.Context);
            }

            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context != null)
            {
                FillAudit(eventData.Context);
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        private void FillAudit(DbContext context)
        {
            var now = DateTime.UtcNow;

            foreach (var entry in context.ChangeTracker.Entries())
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        FillCreation(entry.Entity, now);
                        break;
                    case EntityState.Modified:
                        FillModification(entry.Entity, now);
                        break;
                }
            }
        }

        private void FillCreation(object entity, DateTime now)
        {
            var iface = FindAuditedInterface(entity, typeof(ICreationAudited<>));
            if (iface == null)
                return;

            SetIfEmpty(entity, iface, "CreationTime", now);
            SetIfEmpty(entity, iface, "CreatorId", ResolveUserId(iface.GetGenericArguments()[0]));
            SetIfEmpty(entity, iface, "Creator", ResolveUserName());
        }

        private void FillModification(object entity, DateTime now)
        {
            var iface = FindAuditedInterface(entity, typeof(IModificationAudited<>));
            if (iface == null)
                return;

            SetIfEmpty(entity, iface, "LastModificationTime", now);
            SetIfEmpty(entity, iface, "LastModifierId", ResolveUserId(iface.GetGenericArguments()[0]));
            SetIfEmpty(entity, iface, "Modifier", ResolveUserName());
        }

        /// <summary>找实体实现的 ICreationAudited&lt;TKey&gt;/IModificationAudited&lt;TKey&gt; 闭接口（含继承 IAudit&lt;TKey&gt; 展开）</summary>
        private static Type? FindAuditedInterface(object entity, Type definition)
        {
            return entity.GetType().GetInterfaces().FirstOrDefault(i =>
                i.IsGenericType && i.GetGenericTypeDefinition() == definition);
        }

        /// <summary>接口属性为空（引用 null / 数值 0 / 委托原值）时赋值；接口访问兼容显式实现</summary>
        private static void SetIfEmpty(object entity, Type iface, string propertyName, object? value)
        {
            var property = iface.GetProperty(propertyName)
                ?? entity.GetType().GetProperty(propertyName);
            if (property == null || !property.CanWrite)
                return;

            var current = property.GetValue(entity);

            if (value is string s && string.IsNullOrEmpty(s))
            {
                // 字符串：仅空时填充
                if (!string.IsNullOrEmpty(current as string))
                    return;
            }
            else if (value is null)
            {
                return;
            }
            else if (current != null && !Equals(current, GetDefaultValue(current.GetType())))
            {
                // 非默认值视为已手工赋值
                return;
            }

            if (value != null && property.PropertyType != value.GetType())
            {
                // CreatorId 泛型 TKey（string/long）与 Nullable<DateTime> 类型适配；
                // Nullable 先取底层类型再转换，无法转换则跳过
                try
                {
                    var underlying = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                    value = Convert.ChangeType(value, underlying);
                }
                catch (InvalidCastException)
                {
                    return;
                }
            }

            property.SetValue(entity, value);
        }

        private static object? GetDefaultValue(Type type)
            => type.IsValueType ? Activator.CreateInstance(type) : null;

        private object? ResolveUserId(Type targetType)
        {
            var user = _httpContextAccessor?.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true)
                return GetDefaultValue(targetType);

            // uid（租户用户 JWT）优先，其次 NameIdentifier（Identity/JWT sub 映射）
            var raw = user.FindFirst("uid")?.Value
                      ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(raw))
                return GetDefaultValue(targetType);

            if (targetType == typeof(long) && !long.TryParse(raw, out _))
                return GetDefaultValue(targetType);

            return raw;
        }

        private string ResolveUserName()
        {
            var user = _httpContextAccessor?.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true)
                return string.Empty;

            return user.FindFirst(ClaimTypes.Name)?.Value
                   ?? user.Identity.Name
                   ?? string.Empty;
        }
    }

    public static class AuditInterceptorServiceCollectionExtensions
    {
        /// <summary>
        /// 注册审计戳填充拦截器（单例），供 AddDbContext 的
        /// IServiceProvider 重载 optionsAction 里 AddInterceptors 取用。
        /// </summary>
        public static IServiceCollection AddAuditInterceptor(this IServiceCollection services)
        {
            services.AddSingleton<Interceptors.AuditSaveChangesInterceptor>();
            return services;
        }
    }
}
