using System.Security.Claims;

using Leelite.Framework.Models.Audit;

using Xunit;

namespace Leelite.Framework.XUnitTest.CurrentUser
{
    /// <summary>
    /// UserClaimResolver 分支单测（审计戳拦截器与 CurrentUser 的共用核心，
    /// ResolveUserId 委托它的解析结果）：uid 优先/空串回退/缺失为 null、
    /// 用户名 Name 声明 → Identity.Name → 空串、未认证判定。
    /// 拦截器的 targetType 适配分支（long 不可解析回退默认值、string 直接
    /// 回填）是拦截器私有逻辑，其解析来源即本类覆盖的 raw 值，适配逻辑
    /// 本身未改动（委托重构前后逐行等价）。
    /// </summary>
    public class UserClaimResolverTests
    {
        private static ClaimsPrincipal Principal(params Claim[] claims)
            => new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));

        [Fact]
        public void ResolveRawUserId_Uid_Wins_Over_NameIdentifier()
        {
            var user = Principal(
                new Claim("uid", "1001"),
                new Claim(ClaimTypes.NameIdentifier, "name-id-999"));

            Assert.Equal("1001", UserClaimResolver.ResolveRawUserId(user));
        }

        [Fact]
        public void ResolveRawUserId_Falls_Back_To_NameIdentifier_When_Uid_Empty()
        {
            // uid 声明存在但为空串：与缺失同样回退到 NameIdentifier
            //（2026-12 A7 评审补充的契约——此前 ?? 只对 null 声明缺失回退）
            var user = Principal(
                new Claim("uid", ""),
                new Claim(ClaimTypes.NameIdentifier, "name-id-999"));

            Assert.Equal("name-id-999", UserClaimResolver.ResolveRawUserId(user));
        }

        [Fact]
        public void ResolveRawUserId_Returns_Null_When_No_Id_Claims()
        {
            var user = Principal(new Claim(ClaimTypes.Name, "alice"));

            Assert.Null(UserClaimResolver.ResolveRawUserId(user));
        }

        [Fact]
        public void ResolveUserName_Reads_Name_Claim_First()
        {
            var user = Principal(
                new Claim("uid", "42"),
                new Claim(ClaimTypes.Name, "alice"));

            Assert.Equal("alice", UserClaimResolver.ResolveUserName(user));
        }

        [Fact]
        public void ResolveUserName_Falls_Back_To_Identity_Name()
        {
            // Name 声明缺失但 Identity.Name 经自定义 nameClaimType 命中：
            // 回退到 Identity.Name（如 Identity 登录身份）
            var identity = new ClaimsIdentity(
                new[] { new Claim("uid", "42"), new Claim("my_name_claim", "alice") },
                "TestAuth", "my_name_claim", ClaimTypes.Role);
            var user = new ClaimsPrincipal(identity);

            Assert.Equal("alice", UserClaimResolver.ResolveUserName(user));
        }

        [Fact]
        public void ResolveUserName_Returns_Empty_When_Name_Unresolvable()
        {
            // 已认证但无任何名字来源：返回空串
            var user = Principal(new Claim("uid", "42"));

            Assert.Equal(string.Empty, UserClaimResolver.ResolveUserName(user));
        }

        [Fact]
        public void IsAuthenticated_Null_Principal_Returns_False()
        {
            Assert.False(UserClaimResolver.IsAuthenticated(null));
        }

        [Fact]
        public void IsAuthenticated_Unauthenticated_Identity_Returns_False()
        {
            // 无 authenticationType 的身份未通过认证（后台路径安全语义）
            var user = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("uid", "42") }));

            Assert.False(UserClaimResolver.IsAuthenticated(user));
        }
    }
}
