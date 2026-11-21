using FluentValidation;
using Leelite.Core.Validation;

namespace Leelite.Modules.MultiTenant.Dtos.TenantDtos
{
    public class TenantCreateRequestValidator : Validator<TenantCreateRequest>
    {
        public TenantCreateRequestValidator()
        {
            RuleFor(c => c.Name).NotNull().NotEmpty().MaximumLength(64);
            RuleFor(c => c.Title).NotNull().NotEmpty().MaximumLength(128);
            RuleFor(c => c.Id).MaximumLength(64);
        }
    }
}
