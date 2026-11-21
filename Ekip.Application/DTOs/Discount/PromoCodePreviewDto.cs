namespace Ekip.Application.DTOs.Discount;

public sealed record PromoCodePreviewDto(
    Guid PromoCodeId,
    string Code,
    int DiscountPercent,
    decimal? MaxDiscountAmount,
    decimal OriginalPrice,
    decimal DiscountAmount,
    decimal FinalPayablePrice,
    DateTime ExpiresAtUtc);