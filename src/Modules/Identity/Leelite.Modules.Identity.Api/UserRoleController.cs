using System.Collections.Generic;
using System.Threading.Tasks;
using FluentValidation;
using Leelite.Framework.WebApi;
using Leelite.Modules.Identity.Dtos.UserRoleDtos;
using Leelite.Modules.Identity.Interfaces;
using Leelite.Modules.Identity.Models.UserRoleAgg;
using Leelite.Modules.Identity.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Leelite.Modules.Identity.WebApi
{
    [ApiController]
    [Area("Identity")]
    [Route("api/[area]/[controller]")]
    public class UserRoleController : RESTfulController<UserRole, UserRoleKey, UserRoleDto, UserRoleCreateRequest, UserRoleUpdateRequest, UserRoleQueryParameter>
    {
        private readonly IUserRoleService _service;
        private readonly IRoleService _roleService;
        private readonly IUserService _userService;
        private readonly IUserRoleRepository _userRoleRepository;

        public UserRoleController(
            IUserRoleService service,
            IRoleService roleService,
            IUserService userService,
            IUserRoleRepository userRoleRepository) : base(service)
        {
            _service = service;
            _roleService = roleService;
            _userService = userService;
            _userRoleRepository = userRoleRepository;
        }

        // PUT: api/[area]/[controller]/UserId/RoleId
        [HttpPut("{UserId}/{RoleId}")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public override async Task<ActionResult<UserRoleDto>> Put([FromRoute]UserRoleKey id, [FromBody] UserRoleUpdateRequest updateRequest)
        {
            if (!id.Equals(updateRequest.Id))
            {
                return BadRequest();
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var dto = await _service.UpdateAsync(updateRequest);

                return CreatedAtAction(nameof(Get), new { id = dto.Id }, dto);
            }
            catch (ValidationException e)
            {
                // 应该是 422 UnprocessableEntityResult

                return BadRequest(e);
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!_service.Exists(id))
                {
                    return NotFound();
                }
                else
                {
                    return BadRequest("数据已被更改!");
                    throw;
                }
            }
        }

        /// <summary>
        /// 用户的角色列表（含角色名）。复合键的 FindByIdAsync 无法翻译（Id 被
        /// Ignore、实际主键是 shadow property），存在性检查统一走列表端点。
        /// 路径用多段嵌套：单段 POST 会撞上 RESTful 门的 DELETE {id} 通配（405）。
        /// </summary>
        [HttpGet("{userId}/Roles")]
        public async Task<ActionResult<IList<object>>> GetUserRoles(long userId)
        {
            var result = new List<object>();

            var parameter = new UserRoleQueryParameter { UserId = userId };
            parameter.Pager.Page = 1;
            parameter.Pager.PageSize = 500;

            var userRoles = await _service.GetPageListAsync(parameter);

            foreach (var item in userRoles.Data)
            {
                var role = await _roleService.GetByIdAsync(item.Id.RoleId);
                if (role != null)
                {
                    result.Add(new { roleId = role.Id, roleName = role.Name, description = role.Description });
                }
            }

            return result;
        }

        /// <summary>为用户分配角色（走仓储直写；CreateRequest 空壳不适合通用 Post）</summary>
        [HttpPut("{userId}/Roles/{roleId}")]
        public async Task<IActionResult> Assign(long userId, int roleId)
        {
            var user = await _userService.GetByIdAsync(userId);
            if (user == null)
            {
                return NotFound(new { message = "用户不存在" });
            }

            var role = await _roleService.GetByIdAsync(roleId);
            if (role == null)
            {
                return NotFound(new { message = "角色不存在" });
            }

            var current = await GetUserRolesInternal(userId);
            if (current.Contains(roleId))
            {
                return Ok(new { message = "角色已分配" });
            }

            await _userRoleRepository.AddAsync(new UserRole
            {
                Id = new UserRoleKey { UserId = userId, RoleId = roleId },
                UserId = userId,
            });

            return Ok(new { message = "已分配", roleId, roleName = role.Name });
        }

        /// <summary>移除用户的角色</summary>
        [HttpDelete("{userId}/Roles/{roleId}")]
        public async Task<IActionResult> Revoke(long userId, int roleId)
        {
            var current = await GetUserRolesInternal(userId);
            if (!current.Contains(roleId))
            {
                return NotFound(new { message = "该用户未分配此角色" });
            }

            await _userRoleRepository.RemoveAsync(new UserRole
            {
                Id = new UserRoleKey { UserId = userId, RoleId = roleId },
            });

            return Ok(new { message = "已移除", roleId });
        }

        /// <summary>取用户已分配的角色 ID 集合</summary>
        private async Task<HashSet<int>> GetUserRolesInternal(long userId)
        {
            var result = new HashSet<int>();

            var parameter = new UserRoleQueryParameter { UserId = userId };
            parameter.Pager.Page = 1;
            parameter.Pager.PageSize = 500;

            var userRoles = await _service.GetPageListAsync(parameter);

            foreach (var item in userRoles.Data)
            {
                result.Add(item.Id.RoleId);
            }

            return result;
        }
    }
}
