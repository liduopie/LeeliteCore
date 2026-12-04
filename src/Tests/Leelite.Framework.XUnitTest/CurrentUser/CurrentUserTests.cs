using System.Security.Claims;

using Leelite.AspNetCore.CurrentUser;
using Leelite.Framework.Exceptions;

using Microsoft.AspNetCore.Http;

using Xunit;

namespace Leelite.Framework.XUnitTest.CurrentUser
{
    /// <summary>
    /// ICurrentUser 解析单测：基于 IHttpContextAccessor 读取当前 HTTP 用户——
    /// uid 声明优先于 NameIdentifier（与 AuditSaveChangesInterceptor.ResolveUserId
    /// 同语义，共用 UserClaimResolver）；无 HttpContext（后台路径）时
    /// IsAuthenticated=false、UserId=null、UserIdAsLong 抛 ForbiddenAccessException。
    /// </summary>
    public class CurrentUserTests
    {
        /// <summary>构造挂接给定 principal 的 CurrentUser（默认实现 HttpCurrentUser）</summary>
        private static ICurrentUser Build(ClaimsPrincipal principal)
            => new HttpCurrentUser(
                new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } });

        /// <summary>构造无 HttpContext 的 CurrentUser（后台路径）</summary>
        private static ICurrentUser BuildWithoutHttpContext()
            => new HttpCurrentUser(new HttpContextAccessor());

        [Fact]
        public void Uid_Claim_Wins_Over_NameIdentifier()
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("uid", "1001"),
                new Claim(ClaimTypes.NameIdentifier, "name-id-999"),
            }, "TestAuth"));

            Assert.True(Build(principal).IsAuthenticated);
            Assert.Equal("1001", Build(principal).UserId);
        }

        [Fact]
        public void NameIdentifier_Used_When_Uid_Missing()
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "name-id-999"),
            }, "TestAuth"));

            Assert.Equal("name-id-999", Build(principal).UserId);
        }

        [Fact]
        public void UserId_Falls_Back_To_NameIdentifier_When_Uid_Empty()
        {
            // uid 声明存在但为空串：与缺失同样回退到 NameIdentifier
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("uid", ""),
                new Claim(ClaimTypes.NameIdentifier, "name-id-999"),
            }, "TestAuth"));

            Assert.Equal("name-id-999", Build(principal).UserId);
        }

        [Fact]
        public void UserId_Null_When_Authenticated_Without_Id_Claims()
        {
            // 已认证但两种 Id 声明都缺失：UserId 为 null
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.Name, "alice") }, "TestAuth"));

            var user = Build(principal);

            Assert.True(user.IsAuthenticated);
            Assert.Null(user.UserId);
        }

        [Fact]
        public void UserIdAsLong_Parses_Uid()
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("uid", "42"),
            }, "TestAuth"));

            Assert.Equal(42L, Build(principal).UserIdAsLong);
        }

        [Fact]
        public void UserIdAsLong_Throws_Forbidden_When_Id_Unresolvable()
        {
            // 两者皆无：UserIdAsLong 抛 ForbiddenAccessException（业务门禁语义）
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.Name, "alice") }, "TestAuth"));

            var ex = Assert.Throws<ForbiddenAccessException>(() => Build(principal).UserIdAsLong);
            Assert.Contains("用户 Id", ex.Message);
        }

        [Fact]
        public void UserIdAsLong_Throws_Forbidden_When_Non_Numeric()
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("uid", "not-a-number"),
            }, "TestAuth"));

            Assert.Throws<ForbiddenAccessException>(() => Build(principal).UserIdAsLong);
        }

        [Fact]
        public void Unauthenticated_Principal_Is_Not_Authenticated()
        {
            // IsAuthenticated=false 的身份（无 authenticationType）
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim("uid", "42") }));

            var user = Build(principal);

            Assert.False(user.IsAuthenticated);
            Assert.Null(user.UserId);
            Assert.Throws<ForbiddenAccessException>(() => user.UserIdAsLong);
        }

        [Fact]
        public void No_HttpContext_Background_Path_Is_Unauthenticated()
        {
            var user = BuildWithoutHttpContext();

            Assert.False(user.IsAuthenticated);
            Assert.Null(user.UserId);
            Assert.Null(user.UserName);
            Assert.Throws<ForbiddenAccessException>(() => user.UserIdAsLong);
        }

        [Fact]
        public void UserName_Reads_Name_Claim_Then_Identity_Name()
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("uid", "42"),
                new Claim(ClaimTypes.Name, "alice"),
            }, "TestAuth"));

            Assert.Equal("alice", Build(principal).UserName);
        }

        [Fact]
        public void UserName_Falls_Back_To_Identity_Name_When_Name_Claim_Missing()
        {
            // Name 声明缺失但自定义 nameClaimType 命中：回退到 Identity.Name
            var identity = new ClaimsIdentity(
                new[] { new Claim("uid", "42"), new Claim("my_name_claim", "alice") },
                "TestAuth", "my_name_claim", ClaimTypes.Role);

            Assert.Equal("alice", Build(new ClaimsPrincipal(identity)).UserName);
        }

        [Fact]
        public void UserName_Returns_Null_When_Authenticated_Without_Any_Name()
        {
            // 已认证但 Name 声明与 Identity.Name 皆无：UserName 为 null
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim("uid", "42") }, "TestAuth"));

            Assert.Null(Build(principal).UserName);
        }

        [Fact]
        public void IsInRole_Checks_Role_Claim()
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("uid", "42"),
                new Claim(ClaimTypes.Role, "Admin"),
            }, "TestAuth"));

            var user = Build(principal);

            Assert.True(user.IsInRole("Admin"));
            Assert.False(user.IsInRole("Vendor"));
        }
    }
}
