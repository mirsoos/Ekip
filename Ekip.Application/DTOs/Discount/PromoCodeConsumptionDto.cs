namespace Ekip.Application.DTOs.Discount;

public sealed record PromoCodeConsumptionDto(
    Guid PromoCodeId,
    string Code,
    int DiscountPercent,
    decimal OriginalPrice,
    decimal DiscountAmount,
    decimal FinalPayablePrice);