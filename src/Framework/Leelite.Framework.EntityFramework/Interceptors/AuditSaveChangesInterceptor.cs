using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Framework.Models.Audit;

using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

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
            if (!UserClaimResolver.IsAuthenticated(user))
                return GetDefaultValue(targetType);

            // uid（租户用户 JWT）优先，其次 NameIdentifier（Identity/JWT sub 映射）——
            // 解析规则在 UserClaimResolver（与 HttpCurrentUser 共用，全仓唯一）
            var raw = UserClaimResolver.ResolveRawUserId(user!);

            if (string.IsNullOrEmpty(raw))
                return GetDefaultValue(targetType);

            if (targetType == typeof(long) && !long.TryParse(raw, out _))
                return GetDefaultValue(targetType);

            return raw;
        }

        private string ResolveUserName()
        {
            var user = _httpContextAccessor?.HttpContext?.User;

            return user == null ? string.Empty : UserClaimResolver.ResolveUserName(user);
        }
    }

    public static class AuditInterceptorServiceCollectionExtensions
    {
        /// <summary>
        /// 注册审计戳填充拦截器（单例，TryAdd 幂等——重复调用不覆盖既有注册），
        /// 供 AddDbContext 的 IServiceProvider 重载 optionsAction 里
        /// AddInterceptors 取用；AddNpgsqlDbContextWithAudit 内部已收编本注册。
        /// 工厂委托里做两件事：①经 DI 构造（注入 IHttpContextAccessor——审计身份
        /// 解析完全依赖它，必须走激活注入而不是无参构造）；②经
        /// ProtectedStringConverter.TrySubscribeUnprotectFailed 幂等订阅解密失败
        /// 回调（解密失败记 LogError，回调第一参数是脱敏描述 purpose + 长度，
        /// 不透出密文全文；TrySubscribe 保证多容器解析时后到者不覆盖先到者）
        /// </summary>
        public static IServiceCollection AddAuditInterceptor(this IServiceCollection services)
        {
            services.TryAddSingleton<Interceptors.AuditSaveChangesInterceptor>(sp =>
            {
                Encryption.ProtectedStringConverter.TrySubscribeUnprotectFailed((ciphertextDescription, ex) =>
                {
                    sp.GetService<ILoggerFactory>()?
                        .CreateLogger("Leelite.Framework.EntityFramework.Encryption.ProtectedStringConverter")
                        .LogError(ex, "敏感字段解密失败，返回原密文占位（{Description}）", ciphertextDescription);
                });

                return new Interceptors.AuditSaveChangesInterceptor(sp.GetService<IHttpContextAccessor>());
            });
            return services;
        }
    }
}
