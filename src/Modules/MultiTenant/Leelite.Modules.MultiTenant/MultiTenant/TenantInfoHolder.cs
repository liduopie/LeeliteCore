using Finbuckle.MultiTenant.Abstractions;

namespace Leelite.Modules.MultiTenant.MultiTenant
{
    /// <summary>
    /// 请求级租户解析结果载体（scoped）。UseMultiTenantCore 解析完成后写入
    /// （无条件赋值，含清空——对齐租户残留防泄漏语义）；所有租户化 DbContext
    /// 通过构造注入读取。应用新增租户化 Context 无需再改中间件绑定段。
    /// </summary>
    public class TenantInfoHolder
    {
        public ITenantInfo? Current { get; set; }
    }
}
