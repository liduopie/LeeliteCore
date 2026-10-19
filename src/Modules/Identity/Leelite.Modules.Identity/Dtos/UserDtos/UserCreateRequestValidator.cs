using FluentValidation;
using Leelite.Core.Validation;

namespace Leelite.Modules.Identity.Dtos.UserDtos
{
    public class UserCreateRequestValidator : Validator<UserCreateRequest>
    {
        public UserCreateRequestValidator()
        {
            RuleFor(x => x.Account.UserName)
                .NotEmpty().WithMessage("用户名不能为空")
                .MaximumLength(256).WithMessage("用户名长度不能超过 256 个字符");

            RuleFor(x => x.Password.PasswordHash)
                .NotEmpty().WithMessage("密码不能为空");

            RuleFor(x => x.NickName)
                .NotEmpty().WithMessage("昵称不能为空")
                .MaximumLength(64).WithMessage("昵称长度不能超过 64 个字符");
        }
    }
}
