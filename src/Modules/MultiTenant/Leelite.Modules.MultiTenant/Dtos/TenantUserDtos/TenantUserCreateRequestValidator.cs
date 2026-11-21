using FluentValidation;
using Leelite.Core.Validation;

namespace Leelite.Modules.MultiTenant.Dtos.TenantUserDtos
{
    public class TenantUserCreateRequestValidator : Validator<TenantUserCreateRequest>
    {
        public TenantUserCreateRequestValidator()
        {
            RuleFor(c => c.UserName).NotNull().NotEmpty().MaximumLength(64);
            RuleFor(c => c.Password).NotNull().NotEmpty().MinimumLength(8);
            RuleFor(c => c.Phone).MaximumLength(32);
            RuleFor(c => c.Email).MaximumLength(128).EmailAddress();
        }
    }
}
