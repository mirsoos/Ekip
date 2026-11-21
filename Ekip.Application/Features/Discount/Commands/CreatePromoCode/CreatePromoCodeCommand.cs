using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Discount.Commands.CreatePromoCode;

public sealed record CreatePromoCodeCommand(
    string Code,
    int DiscountPercent,
    int MaxUses,
    DateTime ExpiresAtUtc,
    decimal? MaxDiscountAmount = null,
    Guid? TargetUserId = null) : ICommand<Guid>;