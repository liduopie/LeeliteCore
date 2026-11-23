using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Leelite.Modules.Identity.Models.RoleAgg;
using Leelite.Modules.Identity.Models.UserAgg;
using Leelite.Modules.Identity.Models.UserRoleAgg;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Leelite.Modules.Identity.Stores.UserStore
{
    /// <summary>
    /// Role 体系存储实现（IUserRoleStore）：补齐后 UserManager.SupportsUserRole
    /// 为 true，默认 UserClaimsPrincipalFactory 在签发身份时经 GetRolesAsync
    /// 注入 role claim（RequireRole/IsInRole 授权链生效）。
    /// </summary>
    public partial class UserStore : IUserRoleStore<User>
    {
        private DbSet<UserRole> UserRoles { get { return Context.Set<UserRole>(); } }

        private DbSet<Role> RoleSet { get { return Context.Set<Role>(); } }

        /// <summary>
        /// Adds the specified <paramref name="user"/> to the named role.
        /// </summary>
        /// <param name="user">The user to add to the named role.</param>
        /// <param name="roleName">The name of the role to add the user to.</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/> used to propagate notifications that the operation should be canceled.</param>
        /// <returns>The <see cref="Task"/> that represents the asynchronous operation.</returns>
        public async Task AddToRoleAsync(User user, string roleName, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            if (user == null)
            {
                throw new ArgumentNullException(nameof(user));
            }
            if (string.IsNullOrEmpty(roleName))
            {
                throw new ArgumentNullException(nameof(roleName));
            }

            var roleEntity = await FindRoleByNameAsync(roleName, cancellationToken);
            if (roleEntity == null)
            {
                throw new InvalidOperationException(string.Format(CultureInfo.CurrentCulture, "Role {0} does not exist.", roleName));
            }

            // 聚合复合键经私有字段映射（UserRoleConfiguration），Id setter 同步
            // 写入 _userId/_roleId 主键；CLR UserId 属性映射 FK 列 UserId1，
            // 二者必须同值（同值约束见 UserRoleConfiguration 注释）
            var userRole = new UserRole { UserId = user.Id };
            userRole.Id = new UserRoleKey { UserId = user.Id, RoleId = roleEntity.Id };
            UserRoles.Add(userRole);
        }

        /// <summary>
        /// Removes the specified <paramref name="user"/> from the named role.
        /// </summary>
        /// <param name="user">The user to remove from the named role.</param>
        /// <param name="roleName">The name of the role to remove.</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/> used to propagate notifications that the operation should be canceled.</param>
        /// <returns>The <see cref="Task"/> that represents the asynchronous operation.</returns>
        public async Task RemoveFromRoleAsync(User user, string roleName, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            if (user == null)
            {
                throw new ArgumentNullException(nameof(user));
            }
            if (string.IsNullOrEmpty(roleName))
            {
                throw new ArgumentNullException(nameof(roleName));
            }

            var roleEntity = await FindRoleByNameAsync(roleName, cancellationToken);
            if (roleEntity == null)
            {
                throw new InvalidOperationException(string.Format(CultureInfo.CurrentCulture, "Role {0} does not exist.", roleName));
            }

            // 复合键在私有字段上，用 EF.Property 访问模型内映射属性（可翻译 SQL）
            var userRole = await UserRoles.FirstOrDefaultAsync(
                ur => EF.Property<long>(ur, "_userId") == user.Id
                   && EF.Property<int>(ur, "_roleId") == roleEntity.Id,
                cancellationToken);
            if (userRole != null)
            {
                UserRoles.Remove(userRole);
            }
        }

        /// <summary>
        /// Gets a list of role names the specified <paramref name="user"/> belongs to.
        /// </summary>
        /// <param name="user">The user whose role names should be retrieved.</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/> used to propagate notifications that the operation should be canceled.</param>
        /// <returns>A <see cref="Task{TResult}"/> that contains a list of role names the user belongs to.</returns>
        public async Task<IList<string>> GetRolesAsync(User user, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            if (user == null)
            {
                throw new ArgumentNullException(nameof(user));
            }

            var roleIds = await UserRoles
                .Where(ur => EF.Property<long>(ur, "_userId") == user.Id)
                .Select(ur => EF.Property<int>(ur, "_roleId"))
                .ToListAsync(cancellationToken);

            return await RoleSet
                .Where(r => roleIds.Contains(r.Id))
                .Select(r => r.Name)
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// Returns a flag indicating if the specified user is a member of the named role.
        /// </summary>
        /// <param name="user">The user whose role membership should be checked.</param>
        /// <param name="roleName">The name of the role to be checked.</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/> used to propagate notifications that the operation should be canceled.</param>
        /// <returns>A <see cref="Task{TResult}"/> containing a flag indicating if the user is a member of the named role.</returns>
        public async Task<bool> IsInRoleAsync(User user, string roleName, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            if (user == null)
            {
                throw new ArgumentNullException(nameof(user));
            }
            if (string.IsNullOrEmpty(roleName))
            {
                throw new ArgumentNullException(nameof(roleName));
            }

            var roleEntity = await FindRoleByNameAsync(roleName, cancellationToken);
            if (roleEntity == null)
            {
                return false;
            }

            return await UserRoles.AnyAsync(
                ur => EF.Property<long>(ur, "_userId") == user.Id
                   && EF.Property<int>(ur, "_roleId") == roleEntity.Id,
                cancellationToken);
        }

        /// <summary>
        /// Gets all users in the named role.
        /// </summary>
        /// <param name="roleName">The name of the role whose users should be retrieved.</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/> used to propagate notifications that the operation should be canceled.</param>
        /// <returns>A <see cref="Task{TResult}"/> that contains a list of users in the named role.</returns>
        public async Task<IList<User>> GetUsersInRoleAsync(string roleName, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            if (string.IsNullOrEmpty(roleName))
            {
                throw new ArgumentNullException(nameof(roleName));
            }

            var roleEntity = await FindRoleByNameAsync(roleName, cancellationToken);
            if (roleEntity == null)
            {
                return new List<User>();
            }

            var userIds = await UserRoles
                .Where(ur => EF.Property<int>(ur, "_roleId") == roleEntity.Id)
                .Select(ur => EF.Property<long>(ur, "_userId"))
                .ToListAsync(cancellationToken);

            return await Users
                .Where(u => userIds.Contains(u.Id))
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// Finds the role entity by its normalized name.
        /// </summary>
        /// <param name="normalizedRoleName">The normalized name of the role to find（UserManager 调用 store 前已归一化）.</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/> used to propagate notifications that the operation should be canceled.</param>
        /// <returns>The <see cref="Task"/> that represents the asynchronous operation, containing the role matching the specified name if it exists.</returns>
        private Task<Role> FindRoleByNameAsync(string normalizedRoleName, CancellationToken cancellationToken)
        {
            return RoleSet.FirstOrDefaultAsync(r => r.NormalizedName == normalizedRoleName, cancellationToken);
        }
    }
}
