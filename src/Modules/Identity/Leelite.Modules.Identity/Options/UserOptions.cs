namespace Leelite.Modules.Identity.Options
{
    public class UserOptions
    {
        /// <summary>
        /// 是否开放自助注册。默认 false：管理宿主不允许匿名自助注册后台账号；
        /// 开放注册须经后台设置页显式写入（与 IdentityOptions 设置持久化同源）。
        /// </summary>
        public bool Register { get; set; } = false;
    }
}
