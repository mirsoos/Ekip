using Ekip.Application.Extensions;
using Ekip.Domain.Entities.Discount;
using Ekip.Domain.Errors.Discount;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Discount.Queries.ValidatePromoCode;

public sealed class ValidatePromoCodeQueryValidator : AbstractValidator<ValidatePromoCodeQuery>
{
    public ValidatePromoCodeQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Code)
            .NotEmpty()
            .MinimumLength(PromoCode.MinCodeLength)
            .MaximumLength(PromoCode.MaxCodeLength)
            .WithError(DiscountErrors.InvalidPromoCode);

        RuleFor(x => x.OriginalPrice)
            .GreaterThanOrEqualTo(0m)
            .WithError(DiscountErrors.InvalidOriginalPrice);
    }
}