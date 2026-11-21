using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Discount;
using Ekip.Application.Interfaces.Repositories.Discount;
using Ekip.Domain.Errors.Discount;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Discount.Commands.ConsumePromoCode;

internal sealed class ConsumePromoCodeCommandHandler(
    IPromoCodeRepository promoCodeRepository,
    TimeProvider timeProvider) : ICommandHandler<ConsumePromoCodeCommand, PromoCodeConsumptionDto>
{
    public async Task<Result<PromoCodeConsumptionDto>> Handle(
        ConsumePromoCodeCommand request,
        CancellationToken cancellationToken)
    {
        var promo = await promoCodeRepository.GetByCodeAsync(request.Code, cancellationToken);
        if (promo is null)
            return DiscountErrors.PromoCodeNotFound;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var eligibilityResult = promo.ValidateForUser(request.UserId, utcNow);
        if (eligibilityResult.IsFailure)
            return eligibilityResult.Error;

        var discountResult = promo.CalculateDiscountAmount(request.OriginalPrice);
        if (discountResult.IsFailure)
            return discountResult.Error;

        var consumed = await promoCodeRepository.TryConsumeAtomicallyAsync(
            promo.Id,
            request.UserId,
            utcNow,
            cancellationToken);

        if (!consumed)
            return DiscountErrors.PromoCodeUsageLimitReached;

        var discountAmount = discountResult.Value;
        var finalPayable = request.OriginalPrice - discountAmount;

        return new PromoCodeConsumptionDto(
            PromoCodeId: promo.Id,
            Code: promo.Code,
            DiscountPercent: promo.DiscountPercent,
            OriginalPrice: request.OriginalPrice,
            DiscountAmount: discountAmount,
            FinalPayablePrice: finalPayable);
    }
}