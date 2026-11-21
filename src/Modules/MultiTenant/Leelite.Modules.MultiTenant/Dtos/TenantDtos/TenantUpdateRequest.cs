using Leelite.Framework.Service.Dtos;

namespace Leelite.Modules.MultiTenant.Dtos.TenantDtos
{
    public class TenantUpdateRequest : IUpdateRequest<string>
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Title { get; set; }
        public string? Description { get; set; }
        public string? Icon { get; set; }
        public string? ContactName { get; set; }
        public string? ContactPhone { get; set; }
        public bool IsEnabled { get; set; }
    }
}
