using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Discount;
using Ekip.Application.Interfaces.Queries.Discount;
using Ekip.Domain.Entities.Discount;
using Ekip.Domain.Errors.Discount;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Discount.Queries.ValidatePromoCode;

internal sealed class ValidatePromoCodeQueryHandler(
    IPromoCodeQueries promoCodeQueries,
    TimeProvider timeProvider) : IQueryHandler<ValidatePromoCodeQuery, PromoCodePreviewDto>
{
    public async Task<Result<PromoCodePreviewDto>> Handle(
        ValidatePromoCodeQuery request,
        CancellationToken cancellationToken)
    {
        var promo = await promoCodeQueries.GetByCodeAsync(request.Code, cancellationToken);
        if (promo is null)
            return DiscountErrors.PromoCodeNotFound;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var eligibilityResult = PromoCode.ValidateEligibility(
            promo.IsActive,
            promo.ExpiresAtUtc,
            promo.UsedCount,
            promo.MaxUses,
            promo.TargetUserId,
            request.UserId,
            utcNow);

        if (eligibilityResult.IsFailure)
            return eligibilityResult.Error;

        var discountResult = PromoCode.CalculateDiscount(
            request.OriginalPrice,
            promo.DiscountPercent,
            promo.MaxDiscountAmount);

        if (discountResult.IsFailure)
            return discountResult.Error;

        var discountAmount = discountResult.Value;

        return new PromoCodePreviewDto(
            PromoCodeId: promo.Id,
            Code: promo.Code,
            DiscountPercent: promo.DiscountPercent,
            MaxDiscountAmount: promo.MaxDiscountAmount,
            OriginalPrice: request.OriginalPrice,
            DiscountAmount: discountAmount,
            FinalPayablePrice: request.OriginalPrice - discountAmount,
            ExpiresAtUtc: promo.ExpiresAtUtc);
    }
}