using System.Collections.Generic;
using System.Linq;

using Leelite.AspNetCore.Authorization;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Xunit;

namespace Leelite.Framework.XUnitTest.Authorization
{
    /// <summary>
    /// AddLeeliteAuthorization 单测：直接构造 ServiceCollection + 内存配置，
    /// 不启动宿主（AddLeeliteWebCore 会装配模块化 MVC，副作用太大）。
    /// 验证管理面 Admin 策略注册：角色名缺省/覆盖/空与空白回落、
    /// FallbackPolicy 的存在性与 scheme 绑定、Admin 策略的 AuthenticationSchemes。
    /// </summary>
    public class LeeliteAuthorizationTests
    {
        private const string AdminRoleNameConfigKey = "Leelite:Authorization:AdminRoleName";

        // 期望 scheme 与规格逐字一致（登录 cookie 两种 scheme），不引用实现常量，避免断言与实现共享同一出处
        private static readonly string[] AdminSchemes =
        {
            "Identity.Application",
            CookieAuthenticationDefaults.AuthenticationScheme
        };

        [Fact]
        public void No_Configuration_Defaults_To_Admin_Role()
        {
            var services = new ServiceCollection();

            services.AddLeeliteAuthorization(null);

            var policy = BuildOptions(services).GetPolicy(LeeliteAuthorizationDefaults.AdminPolicy);

            Assert.NotNull(policy);
            Assert.Contains(LeeliteAuthorizationDefaults.AdminRoleName, RoleRequirement(policy).AllowedRoles);
        }

        [Fact]
        public void Configured_RoleName_Overrides_Default()
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string> { [AdminRoleNameConfigKey] = "OpsAdmin" })
                .Build();
            var services = new ServiceCollection();

            services.AddLeeliteAuthorization(configuration);

            var policy = BuildOptions(services).GetPolicy(LeeliteAuthorizationDefaults.AdminPolicy);

            Assert.NotNull(policy);
            Assert.Contains("OpsAdmin", RoleRequirement(policy).AllowedRoles);
            Assert.DoesNotContain(LeeliteAuthorizationDefaults.AdminRoleName, RoleRequirement(policy).AllowedRoles);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Blank_Configured_RoleName_Falls_Back_To_Admin(string configuredRoleName)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string> { [AdminRoleNameConfigKey] = configuredRoleName })
                .Build();
            var services = new ServiceCollection();

            services.AddLeeliteAuthorization(configuration);

            var policy = BuildOptions(services).GetPolicy(LeeliteAuthorizationDefaults.AdminPolicy);

            Assert.NotNull(policy);
            Assert.Contains(LeeliteAuthorizationDefaults.AdminRoleName, RoleRequirement(policy).AllowedRoles);
        }

        [Fact]
        public void FallbackPolicy_Kept_With_Identity_Cookie_Schemes()
        {
            var services = new ServiceCollection();

            services.AddLeeliteAuthorization(null);

            var fallback = BuildOptions(services).FallbackPolicy;

            // FallbackPolicy 仍存在、语义不变：要求已认证且只认管理面 cookie 两种 scheme
            Assert.NotNull(fallback);
            Assert.Contains(fallback.Requirements, r => r is DenyAnonymousAuthorizationRequirement);
            Assert.Equal(AdminSchemes, fallback.AuthenticationSchemes);
        }

        [Fact]
        public void Admin_Policy_Binds_Exactly_Identity_Cookie_Schemes()
        {
            var services = new ServiceCollection();

            services.AddLeeliteAuthorization(null);

            var policy = BuildOptions(services).GetPolicy(LeeliteAuthorizationDefaults.AdminPolicy);

            Assert.NotNull(policy);
            // 要求已认证（RequireAuthenticatedUser 注册的 DenyAnonymousAuthorizationRequirement）
            Assert.Contains(policy.Requirements, r => r is DenyAnonymousAuthorizationRequirement);
            // 恰为 Identity.Application 与 Cookies 两个 scheme（不多不少、按注册顺序）
            Assert.Equal(AdminSchemes, policy.AuthenticationSchemes);
            // 反向守护：LeeliteAuthorizationDefaults.AdminSchemes（attribute 消费的
            // const 字面量，无法引用 IdentityConstants）与注册侧值一致——任一侧漂移都会红
            Assert.Equal(LeeliteAuthorizationDefaults.AdminSchemes, string.Join(",", policy.AuthenticationSchemes));
        }

        // —— ResolveAdminRoleName：策略注册与 Hangfire 面板过滤器共用的角色名解析 ——
        // 期望值使用字面量 "Admin"，不引用实现常量，避免断言与实现共享同一出处

        [Fact]
        public void ResolveAdminRoleName_No_Configuration_Falls_Back_To_Admin()
        {
            Assert.Equal("Admin", LeeliteAuthorizationDefaults.ResolveAdminRoleName(null));
        }

        [Fact]
        public void ResolveAdminRoleName_Configured_Value_Is_Used()
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string> { [AdminRoleNameConfigKey] = "OpsAdmin" })
                .Build();

            Assert.Equal("OpsAdmin", LeeliteAuthorizationDefaults.ResolveAdminRoleName(configuration));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void ResolveAdminRoleName_Blank_Configured_Value_Falls_Back_To_Admin(string configuredRoleName)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string> { [AdminRoleNameConfigKey] = configuredRoleName })
                .Build();

            Assert.Equal("Admin", LeeliteAuthorizationDefaults.ResolveAdminRoleName(configuration));
        }

        /// <summary>从策略 Requirements 中取出角色要求（RequireRole 注册的 RolesAuthorizationRequirement）</summary>
        private static RolesAuthorizationRequirement RoleRequirement(AuthorizationPolicy policy)
        {
            return Assert.Single(policy.Requirements.OfType<RolesAuthorizationRequirement>());
        }

        /// <summary>构建容器并取出经 AddAuthorization 配置的 AuthorizationOptions</summary>
        private static AuthorizationOptions BuildOptions(IServiceCollection services)
        {
            using var provider = services.BuildServiceProvider();
            return provider.GetRequiredService<IOptions<AuthorizationOptions>>().Value;
        }
    }
}
