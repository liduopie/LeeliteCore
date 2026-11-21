using Leelite.Framework.Service.Dtos;

namespace Leelite.Modules.MultiTenant.Dtos.TenantDtos
{
    public class TenantDto : IDto<string>
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Title { get; set; }
        public string? Description { get; set; }
        public string? Icon { get; set; }
        public string? WxAppId { get; set; }
        public string? WxOriginalId { get; set; }
        public string? AppBundleId { get; set; }
        public string? ApiKey { get; set; }
        public string? ContactName { get; set; }
        public string? ContactPhone { get; set; }
        public bool IsEnabled { get; set; }
        public bool IsDeleted { get; set; }
    }
}
