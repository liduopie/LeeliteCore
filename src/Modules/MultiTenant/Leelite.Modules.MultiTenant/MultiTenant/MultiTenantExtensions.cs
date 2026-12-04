using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.AspNetCore;
using Finbuckle.MultiTenant.AspNetCore.Extensions;
using Finbuckle.MultiTenant.Extensions;

using Leelite.Modules.MultiTenant.Authentication;
using Leelite.Modules.MultiTenant.Contexts;
using Leelite.Modules.MultiTenant.MultiTenant;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Extensions.DependencyInjection
{
    /// <summary>
    /// Finbuckle.MultiTenant 装配：第三方库仅在 MultiTenant 模块装配层出现，
    /// 业务侧只面对 ITenant 抽象与租户过滤。
    /// </summary>
    public static class MultiTenantExtensions
    {
        /// <summary>
        /// context.Items 键：TenantBearer 认证结果（仅作租户声明来源）。
        /// 用私有对象实例避免与其它中间件的字符串键冲突。
        /// </summary>
        private static readonly object TenantAuthResultItemKey = new object();
        /// <summary>
        /// 注册多租户管线与多租户 DbContext（标准 scoped 注册：按请求绑定
        /// TenantInfo，无池化残留问题）。策略解析顺序：API Key → X-Tenant-Id 头
        /// → JWT/身份声明；注意带有效 TenantBearer 的请求最终以令牌 tenant_id
        /// 声明为准（见 <see cref="UseMultiTenantCore"/>），请求头/ApiKey 的解析
        /// 结果被忽略。需要 Route 段解析时在此追加 WithRouteStrategy。
        /// </summary>
        public static IServiceCollection AddMultiTenantCore(this IServiceCollection services, IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("Default");

            // UseNpgsql + 审计拦截器 + PendingModelChangesWarning 压制三件事一体注册
            //（收编原手写 AddDbContext 段，行为等价）
            services.AddNpgsqlDbContextWithAudit<MultiTenantContext>(connectionString);

            // 请求级租户解析结果载体：租户化 DbContext 基类构造注入读取
            services.AddScoped<TenantInfoHolder>();

            services.AddMultiTenant<TenantInfo>()
                .WithStore<MultiTenantStore>(Microsoft.Extensions.DependencyInjection.ServiceLifetime.Scoped)
                .WithStrategy<ApiKeyTenantStrategy>(Microsoft.Extensions.DependencyInjection.ServiceLifetime.Scoped)
                .WithHeaderStrategy("X-Tenant-Id")
                .WithClaimStrategy(TenantAuthDefaults.TenantClaimType);

            return services;
        }

        // 本段起启用 nullable 注释上下文（中间件与决策方法的可空标注需要）；
        // 文件前半部的存量装配代码保持原有上下文不动
#nullable enable
        /// <summary>
        /// 多租户解析中间件。放在 UseAuthentication 之后、UseAuthorization 之前。
        /// 对 TenantBearer 方案显式认证一次——JwtBearer 是命名 scheme，其认证
        /// 默认发生在授权阶段（晚于本中间件），不提前认证拿不到令牌声明；
        /// 认证结果仅存入 context.Items（不改写 context.User——无限定 scheme
        /// 的 [Authorize] 端点不得接受 TenantBearer；租户端点由授权阶段按显式
        /// scheme 认证填充 User）。
        /// 带有效 Bearer 的请求其租户强制取自令牌租户声明（经存储解析，
        /// 禁用/已删租户解析不到），X-Tenant-Id 头与 ApiKey 的解析结果被忽略
        /// ——防持 A 租户令牌伪造头横向切换租户；Finbuckle 上下文同步回写为
        /// 最终决定（单一真相源，防后续消费者读到头/ApiKey 解析出的伪造租户）。
        /// 匿名/无令牌请求、令牌无效（认证结果为 Fail）均不写入 Items，按无
        /// Bearer 请求处理：沿用 Finbuckle 解析结果（ApiKey/请求头等策略）；
        /// 无效令牌对受保护端点无害——授权阶段会拒绝它。
        /// 最终结果无条件写入 TenantInfoHolder（含 null 清空，防请求间残留），
        /// 所有租户化 DbContext 经基类读取，应用新增 Context 无需改此处。
        /// </summary>
        public static IApplicationBuilder UseMultiTenantCore(this IApplicationBuilder app)
        {
            // 显式认证 TenantBearer：命名 scheme 的认证默认发生在授权阶段（晚于
            // 本中间件），须提前认证才能拿到声明；结果只作为租户声明来源存入
            // context.Items，不触碰 context.User（见上方注释）
            app.Use(async (context, next) =>
            {
                var result = await context.AuthenticateAsync(TenantAuthDefaults.SchemeName);
                if (result.Succeeded)
                    context.Items[TenantAuthResultItemKey] = result;

                await next(context);
            });

            app.UseMultiTenant();

            app.Use(async (context, next) =>
            {
                var accessor = context.RequestServices.GetService<IMultiTenantContextAccessor>();
                var holder = context.RequestServices.GetService<TenantInfoHolder>();

                if (accessor != null && holder != null)
                {
                    var resolvedTenant = accessor.MultiTenantContext?.TenantInfo;

                    ITenantInfo? current;
                    if (context.Items.TryGetValue(TenantAuthResultItemKey, out var value)
                        && value is AuthenticateResult bearerResult)
                    {
                        // Bearer 身份：租户强制取自令牌声明，按声明查存储
                        //（Store 已过滤禁用/已删租户），不回退到头/ApiKey 解析结果
                        var claim = bearerResult.Principal?.FindFirst(TenantAuthDefaults.TenantClaimType)?.Value;

                        ITenantInfo? claimedTenant = null;
                        if (!string.IsNullOrEmpty(claim))
                        {
                            var store = context.RequestServices.GetService<IMultiTenantStore<TenantInfo>>();
                            claimedTenant = store == null ? null : await store.GetByIdentifierAsync(claim);
                        }

                        current = ResolveCurrentTenant(true, claimedTenant, resolvedTenant);

                        // 单一真相源：Finbuckle 上下文此时尚是头/ApiKey/声明策略的
                        // 解析结果（可能为伪造租户），替换为最终决定（含 null）。
                        // TenantInfo 为 init-only 属性，经 Finbuckle 10.1.1 公开扩展
                        // SetTenantInfo 整体替换上下文（内部同步更新 AsyncLocal 上下文
                        // 与 HttpContext.Items 两处）；形参声明非可空，传 null
                        //（声明解析不到的租户）以 ! 压制可空警告——实测 null 写入后
                        // IsResolved=false，Items 与 accessor 指向同一个 TenantInfo
                        // 为 null 的上下文（管道级测试
                        // Pipeline_Bearer_Unresolvable_Claim_Clears_Tenant_Everywhere 守护）。
                        // 第二参数必须传 false：传 true 会重建 RequestServices，
                        // 使本中间件之前解析到的 TenantInfoHolder 与下游解析到的
                        // 不再是同一个 scope 实例（租户化 DbContext 等随之失联）。
                        context.SetTenantInfo(((TenantInfo?)current)!, resetServiceProviderScope: false);
                    }
                    else
                    {
                        current = ResolveCurrentTenant(false, null, resolvedTenant);
                    }

                    holder.Current = current;
                }

                await next(context);
            });

            return app;
        }

        /// <summary>
        /// 最终租户决策（纯函数，可测）：Bearer 身份的租户强制取自令牌
        /// 声明解析结果——解析到即用声明租户（即使请求头/ApiKey 解析出
        /// 另一租户），声明缺失或解析不到传 null（绝不回退到其他解析结果，
        /// 防伪造头切换租户）；无 Bearer 沿用 Finbuckle 解析结果（null 亦
        /// 原样写入 holder，含清空语义）。
        /// </summary>
        /// <param name="hasBearerResult">是否存在有效的 TenantBearer 认证结果</param>
        /// <param name="claimedTenant">按令牌声明查存储得到的租户（声明缺失/解析不到为 null）</param>
        /// <param name="resolvedTenant">Finbuckle 管线解析出的租户（头/ApiKey/声明策略）</param>
        /// <returns>应写入 TenantInfoHolder.Current 的租户；null 表示清空</returns>
        public static ITenantInfo? ResolveCurrentTenant(
            bool hasBearerResult,
            ITenantInfo? claimedTenant,
            ITenantInfo? resolvedTenant)
        {
            if (hasBearerResult)
                return claimedTenant;

            return resolvedTenant;
        }
#nullable restore
    }
}
