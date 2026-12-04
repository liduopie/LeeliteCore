#nullable enable
using Xunit;

namespace Leelite.Framework.XUnitTest.TestInfrastructure
{
    /// <summary>
    /// xUnit collection 定义：ProtectedStringConverter 的 provider 与 UnprotectFailed
    /// 回调均为进程级静态状态，AddAuditInterceptor() 解析拦截器时会（幂等地）登记
    /// 全局回调——凡解析审计拦截器或 Init/替换该静态状态的测试类都归入本 collection
    /// 并禁用并行，防相互踩踏与释放后的容器残留在回调里
    /// </summary>
    [CollectionDefinition(TestCollections.ProtectedStringConverterStaticState, DisableParallelization = true)]
    public sealed class ProtectedStringConverterStaticStateCollection
    {
    }

    /// <summary>
    /// xUnit collection 定义：HostManager.Context 是进程级静态状态。测试临时置空
    /// HostServices 的窗口内，若并行的用例首次触发织入切面的进程级单例构造
    /// （UnitOfWorkAspect 等无保护地访问 HostServices），会被 CLR 永久缓存为
    /// 类型初始化失败——凡读写 HostManager.Context 的测试类都归入本 collection
    /// 并禁用并行。会触发织入切面的用例同样归入本 collection（切面构造时无保护地
    /// 访问 HostServices——EFStoreTests 经 EFStore 上的 CommonAspects 触发验证切面），
    /// 新增此类用例时照此标注
    /// </summary>
    [CollectionDefinition(TestCollections.HostManagerStaticState, DisableParallelization = true)]
    public sealed class HostManagerStaticStateCollection
    {
    }

    /// <summary>collection 名常量</summary>
    public static class TestCollections
    {
        /// <summary>
        /// ProtectedStringConverter 静态状态专用 collection（DisableParallelization）：
        /// ProtectedStringConverterTests / AuditInterceptorUnprotectFailedSubscriptionTests /
        /// AuditSaveChangesInterceptorTests / AddNpgsqlDbContextWithAuditTests 均在其中
        /// </summary>
        public const string ProtectedStringConverterStaticState = "ProtectedStringConverterStaticState";

        /// <summary>
        /// HostManager.Context 静态状态专用 collection（DisableParallelization）：
        /// DebugLogAspectTests 的直构用例会临时置空 HostServices；
        /// EFStoreTests 读写 HostServices 并会触发织入切面的构造
        /// </summary>
        public const string HostManagerStaticState = "HostManagerStaticState";
    }
}
