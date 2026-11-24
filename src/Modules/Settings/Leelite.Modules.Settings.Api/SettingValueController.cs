using Leelite.Framework.WebApi;
using Leelite.Modules.Settings.Dtos.SettingValueDtos;
using Leelite.Modules.Settings.Interfaces;
using Leelite.Modules.Settings.Models.SettingValueAgg;

using Microsoft.AspNetCore.Mvc;

namespace Leelite.Modules.Settings.WebApi
{
    /// <summary>
    /// 设置值 RESTful 门面（复合主键 TenantId/UserId/Name——TenantId=0 且
    /// UserId=0 为应用配置层）。
    ///
    /// B4 修复（询价平台配置项页写通道）：删除历史遗留的 Put override
    /// （[HttpPut("{LoginProvider}/{ProviderKey}")] + [FromRoute] 复合键——
    /// 路由段名源自旧 Identity UserLogins 复制件，与 SettingValueKey 三属性
    /// 全不匹配，route 绑定恒为默认值 → 与 body Id 比较必 400；传真实三段
    /// 复合键则路由不匹配 404——更新已存在行无可用通道）。删除后基类
    /// RESTfulController.Put（[HttpPut("{id}")] + id [FromQuery]）生效：
    /// PUT api/Settings/SettingValue/{Name}?TenantId=&amp;UserId=&amp;Name= 形态
    /// 复合键经 query 绑定实测可达（基类 id 与 body.Id 一致性校验保留）。
    /// B5 编码修复：类头 XML 注释原为 GBK 字节（4b79c23 引入），重写为
    /// UTF-8——仅注释文本，代码逻辑零改动。
    /// 注意：[Area] 特性必须在派生类上——基类路由模板的 [area] token
    /// 从派生类特性解析，缺失会导致宿主启动期路由解析失败（B4 回归教训）。
    /// </summary>
    [ApiController]
    [Area("Settings")]
    [Route("api/[area]/[controller]")]
    public class SettingValueController : RESTfulController<SettingValue, SettingValueKey, SettingValueDto, SettingValueCreateRequest, SettingValueUpdateRequest, SettingValueQueryParameter>
    {
        public SettingValueController(ISettingValueService service) : base(service)
        {
        }
    }
}
