using FluentValidation;
using Leelite.Core.Validation;

namespace Leelite.Modules.MultiTenant.Dtos.TenantDtos
{
    public class TenantUpdateRequestValidator : Validator<TenantUpdateRequest>
    {
        public TenantUpdateRequestValidator()
        {
            RuleFor(c => c.Name).NotNull().NotEmpty().MaximumLength(64);
            RuleFor(c => c.Title).NotNull().NotEmpty().MaximumLength(128);
        }
    }
}
