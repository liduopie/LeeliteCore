using System;
using System.Collections.Generic;
using Leelite.Framework.Domain.Aggregate;
using Leelite.Framework.Domain.Model;

namespace Leelite.Modules.Identity.Models.UserRoleAgg
{
    /// <summary>
    /// Represents the link between a user and a role.
    /// </summary>
    public class UserRole : AggregateRoot<UserRoleKey>
    {
        private long _userId;
        private int _roleId;

        public override UserRoleKey Id
        {
            get
            {
                return new UserRoleKey()
                {
                    UserId = _userId,
                    RoleId = _roleId
                };
            }
            set
            {
                _userId = value.UserId;
                _roleId = value.RoleId;
            }
        }

        /// <summary>
        /// Identity 约定为 TUserRole 创建的 "UserId" 属性（映射 FK 列 UserId1），
        /// 需与主键 _userId 同值，否则插入触发 FK 违反；绑定真实 CLR 属性供赋值
        /// </summary>
        public long UserId { get; set; }
    }

    public class UserRoleKey : ValueObject<UserRoleKey>
    {
        /// <summary>
        /// Gets or sets the primary key of the user that is linked to a role.
        /// </summary>
        public long UserId { get; set; }

        /// <summary>
        /// Gets or sets the primary key of the role that is linked to the user.
        /// </summary>
        public int RoleId { get; set; }

        protected override IEnumerable<object> GetAttributesToIncludeInEqualityCheck()
        {
            return new object[] { UserId, RoleId };
        }
    }
}
