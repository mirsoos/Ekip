using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Discount;
using Ekip.Domain.Entities.Discount;
using Ekip.Domain.Errors.Discount;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Discount.Commands.CreatePromoCode;

internal sealed class CreatePromoCodeCommandHandler(
    IPromoCodeRepository promoCodeRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreatePromoCodeCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        CreatePromoCodeCommand request,
        CancellationToken cancellationToken)
    {
        if (await promoCodeRepository.ExistsByCodeAsync(request.Code, cancellationToken))
            return DiscountErrors.DuplicatePromoCode;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var promoResult = PromoCode.Create(
            code: request.Code,
            discountPercent: request.DiscountPercent,
            maxUses: request.MaxUses,
            expiresAtUtc: request.ExpiresAtUtc,
            utcNow: utcNow,
            maxDiscountAmount: request.MaxDiscountAmount,
            targetUserId: request.TargetUserId);

        if (promoResult.IsFailure)
            return promoResult.Error;

        var promo = promoResult.Value;
        promoCodeRepository.Add(promo);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return promo.Id;
    }
}