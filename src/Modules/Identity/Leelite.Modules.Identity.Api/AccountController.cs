using System.Linq;
using System.Threading.Tasks;

using Leelite.AspNetCore.Authorization;
using Leelite.Modules.Identity.Models.UserAgg;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;

namespace Leelite.Modules.Identity.WebApi
{
    /// <summary>
    /// SPA 账号会话端点 —— Identity Cookie 认证入口。
    /// SPA 与宿主同源部署（或经代理转发），Cookie 由 SignInManager 签发，
    /// 取代已退役的 OIDC 授权码流 SPA 客户端。
    /// </summary>
    [ApiController]
    [Area("Identity")]
    [Route("api/[area]/[controller]/[action]")]
    public class AccountController : ControllerBase
    {
        private readonly SignInManager<User> _signInManager;
        private readonly UserManager<User> _userManager;

        public AccountController(SignInManager<User> signInManager, UserManager<User> userManager)
        {
            _signInManager = signInManager;
            _userManager = userManager;
        }

        public sealed class LoginRequest
        {
            public string UserName { get; set; }
            public string Password { get; set; }
            public bool RememberMe { get; set; }
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            if (string.IsNullOrEmpty(request?.UserName) || string.IsNullOrEmpty(request.Password))
            {
                return BadRequest(new { message = "用户名或密码不能为空" });
            }

            var result = await _signInManager.PasswordSignInAsync(
                request.UserName, request.Password, request.RememberMe, lockoutOnFailure: true);

            if (!result.Succeeded)
            {
                return Unauthorized(new { message = "用户名或密码错误" });
            }

            var user = await _userManager.FindByNameAsync(request.UserName);
            return Ok(new { user?.Id, userName = request.UserName, nickName = user?.NickName });
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Me()
        {
            var user = await _userManager.FindByNameAsync(User.Identity?.Name ?? string.Empty);
            if (user == null)
            {
                return Unauthorized();
            }

            return Ok(new { user.Id, userName = user.Account.UserName, nickName = user.NickName });
        }

        /// <summary>
        /// 登出 —— 显式 [Authorize]：仅要求已认证，不限定角色与 scheme。
        /// 兜底策略（FallbackPolicy）同样不要求 Admin，但只认管理面 cookie scheme；
        /// 此处写明意图，不再隐式依赖兜底策略（改动前后均允许任意已登录用户登出）。
        /// </summary>
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return Ok();
        }

        /// <summary>
        /// 开发环境播种演示用户（仅 Development 环境可用）。
        /// 凭据由调用方指定，源码不落任何默认口令。
        /// </summary>
        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> SeedDemoUser(
            [FromServices] IWebHostEnvironment env,
            [FromQuery] string userName,
            [FromQuery] string password)
        {
            if (!env.IsDevelopment())
            {
                return NotFound();
            }

            if (string.IsNullOrEmpty(userName) || string.IsNullOrEmpty(password))
            {
                return BadRequest(new { message = "userName 与 password 必填" });
            }

            if (await _userManager.FindByNameAsync(userName) != null)
            {
                return Ok(new { seeded = false, message = "用户已存在" });
            }

            var result = await _userManager.CreateAsync(
                new User { NickName = "演示用户", Account = new UserAccount { UserName = userName } },
                password);

            if (!result.Succeeded)
            {
                return BadRequest(new { message = string.Join("; ", result.Errors) });
            }

            return Ok(new { seeded = true, userName });
        }

        /// <summary>
        /// 管理端新增用户 —— 必须走 UserManager 哈希管线；
        /// 通用 CRUD Post 端点不处理密码哈希（PasswordHash 原样落库），禁用于建号。
        /// </summary>
        public sealed class CreateUserRequest
        {
            public string UserName { get; set; }
            public string NickName { get; set; }
            public string Password { get; set; }
        }

        /// <summary>
        /// 管理端新增用户 —— 建号属于管理动作，收口为管理面 Admin 策略。
        /// </summary>
        [HttpPost]
        [Authorize(Policy = LeeliteAuthorizationDefaults.AdminPolicy, AuthenticationSchemes = LeeliteAuthorizationDefaults.AdminSchemes)]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.UserName)
                || string.IsNullOrWhiteSpace(request.NickName)
                || string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { message = "用户名、昵称、密码不能为空" });
            }

            if (await _userManager.FindByNameAsync(request.UserName) != null)
            {
                return BadRequest(new { message = "用户名已存在" });
            }

            var result = await _userManager.CreateAsync(
                new User { NickName = request.NickName, Account = new UserAccount { UserName = request.UserName } },
                request.Password);

            if (!result.Succeeded)
            {
                return BadRequest(new { message = string.Join("; ", result.Errors.Select(e => e.Description)) });
            }

            var user = await _userManager.FindByNameAsync(request.UserName);
            return Ok(new { user?.Id, userName = request.UserName, nickName = request.NickName });
        }
    }
}
