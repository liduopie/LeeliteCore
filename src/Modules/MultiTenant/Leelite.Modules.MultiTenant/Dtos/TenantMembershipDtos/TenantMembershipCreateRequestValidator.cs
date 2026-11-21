using System;

using FluentValidation;
using Leelite.Core.Validation;

namespace Leelite.Modules.MultiTenant.Dtos.TenantMembershipDtos
{
    public class TenantMembershipCreateRequestValidator : Validator<TenantMembershipCreateRequest>
    {
        public TenantMembershipCreateRequestValidator()
        {
            RuleFor(c => c.TenantId).NotNull().NotEmpty().MaximumLength(64);
            RuleFor(c => c.ExpireTime).Must((r, t) => t > r.StartTime)
                .WithMessage("到期时间必须晚于开始时间。");
        }
    }
}
