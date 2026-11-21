using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Discount;

namespace Ekip.Application.Features.Discount.Commands.ConsumePromoCode;

public sealed record ConsumePromoCodeCommand(
    Guid UserId,
    string Code,
    decimal OriginalPrice) : ICommand<PromoCodeConsumptionDto>;