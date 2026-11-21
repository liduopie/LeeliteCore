using System;

using Finbuckle.MultiTenant.EntityFrameworkCore;

using Leelite.Framework.Domain.Aggregate;
using Leelite.Framework.Models.Audit;
using Leelite.Framework.Models.Enabled;
using Leelite.Framework.Models.SoftDelete;
using Leelite.Framework.Models.Tenant;

namespace Leelite.Modules.MultiTenant.Models.TenantUserAgg
{
    public enum TenantUserType
    {
        TenantAdmin,
        TenantUser,
        Member,
        AI
    }

    /// <summary>
    /// 租户用户：租户空间内的 C 端账号（小程序/轻量密码登录）。
    /// 与 Identity 模块的管理员 User 是两套体系；实现 ITenant&lt;string&gt; 接口，
    /// 由 MultiTenantDbContext 基类自动接入租户行级隔离。
    /// </summary>
    public class TenantUser : AggregateRoot<long>, ITenant<string>, IEnabled, ISoftDelete, IAudit<long>
    {
        public string UserName { get; set; } = default!;

        /// <summary>PBKDF2 哈希，格式 iterations.hex-salt.hex-hash（见 TenantUserService）</summary>
        public string PasswordHash { get; set; } = default!;
        public TenantUserType UserType { get; set; } = TenantUserType.Member;
        public string? NickName { get; set; }
        public string? Avatar { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? WxOpenId { get; set; }
        public string? WxUnionId { get; set; }
        public DateTime? WxBindTime { get; set; }
        public DateTime? LastLoginTime { get; set; }

        /// <summary>租户标识（ITenant&lt;string&gt; 实现，引用 Tenant.Id，行级隔离键）</summary>
        public string TenantId { get; set; } = default!;

        #region IAudit<long>

        public bool IsDeleted { get; set; }
        public bool IsEnabled { get; set; } = true;
        public long CreatorId { get; set; }
        public string Creator { get; set; }
        public DateTime? CreationTime { get; set; }
        public long LastModifierId { get; set; }
        public string Modifier { get; set; }
        public DateTime? LastModificationTime { get; set; }

        #endregion
    }
}
