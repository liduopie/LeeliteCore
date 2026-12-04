using Leelite.Modules.Identity.Options;

using Xunit;

namespace Leelite.Framework.XUnitTest.Identity
{
    /// <summary>
    /// Identity 用户选项默认值测试：注册开关默认必须关闭（安全默认）。
    /// 管理宿主不允许匿名自助注册后台账号；开发环境开放注册经后台设置显式写入。
    /// </summary>
    public class UserOptionsTests
    {
        [Fact]
        public void Register_Defaults_To_False()
        {
            var options = new UserOptions();

            Assert.False(options.Register);
        }
    }
}
