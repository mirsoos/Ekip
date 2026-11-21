using Ekip.Application.Extensions;
using Ekip.Domain.Entities.Discount;
using Ekip.Domain.Errors.Discount;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Extensions;
using FluentValidation;

namespace Ekip.Application.Features.Discount.Commands.CreatePromoCode;

public sealed class CreatePromoCodeCommandValidator : AbstractValidator<CreatePromoCodeCommand>
{
    public CreatePromoCodeCommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty()
            .WithError(DiscountErrors.InvalidPromoCode)
            .Must(c => !string.IsNullOrWhiteSpace(c) &&
                       c.Trim().Length is >= PromoCode.MinCodeLength and <= PromoCode.MaxCodeLength &&
                       c.Trim().ToUpperInvariant().IsValidPromoCodeFormat())
            .WithError(DiscountErrors.InvalidPromoCode);

        RuleFor(x => x.DiscountPercent)
            .InclusiveBetween(1, 100)
            .WithError(DiscountErrors.InvalidDiscountPercent);

        RuleFor(x => x.MaxUses)
            .GreaterThanOrEqualTo(1)
            .WithError(DiscountErrors.InvalidMaxUses);

        RuleFor(x => x.MaxDiscountAmount)
            .GreaterThan(0m)
            .WithError(DiscountErrors.InvalidMaxDiscountAmount)
            .When(x => x.MaxDiscountAmount.HasValue);

        RuleFor(x => x.TargetUserId)
            .NotEqual(Guid.Empty)
            .WithError(UserErrors.InvalidUserId)
            .When(x => x.TargetUserId.HasValue);
    }
}