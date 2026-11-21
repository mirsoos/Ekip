namespace Ekip.Application.DTOs.Discount;

public sealed record PromoCodeSnapshotDto(
    Guid Id,
    string Code,
    int DiscountPercent,
    decimal? MaxDiscountAmount,
    int MaxUses,
    int UsedCount,
    Guid? TargetUserId,
    bool IsActive,
    DateTime ExpiresAtUtc);