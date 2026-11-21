using Ekip.Domain.Base;
using Ekip.Domain.Errors.Discount;
using Ekip.Domain.Events.Discount;
using Ekip.Domain.Extensions;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Discount;

public class PromoCode : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public const int MinCodeLength = 3;
    public const int MaxCodeLength = 50;

    public string Code { get; private set; } = null!;
    public int DiscountPercent { get; private set; }
    public decimal? MaxDiscountAmount { get; private set; }
    public int MaxUses { get; private set; }
    public int UsedCount { get; private set; }
    public Guid? TargetUserId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private PromoCode() { }

    private PromoCode(
        string code,
        int discountPercent,
        decimal? maxDiscountAmount,
        int maxUses,
        Guid? targetUserId,
        DateTime expiresAtUtc,
        DateTime createdAtUtc)
    {
        Code = code;
        DiscountPercent = discountPercent;
        MaxDiscountAmount = maxDiscountAmount;
        MaxUses = maxUses;
        UsedCount = 0;
        TargetUserId = targetUserId;
        IsActive = true;
        ExpiresAtUtc = expiresAtUtc;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<PromoCode> Create(
        string code,
        int discountPercent,
        int maxUses,
        DateTime expiresAtUtc,
        DateTime utcNow,
        decimal? maxDiscountAmount = null,
        Guid? targetUserId = null)
    {
        if (targetUserId.HasValue && targetUserId.Value == Guid.Empty)
            throw new ArgumentException("TargetUserId cannot be an empty GUID when provided.", nameof(targetUserId));

        List<Error>? errors = null;

        var normalizedCode = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalizedCode.Length is < MinCodeLength or > MaxCodeLength || !normalizedCode.IsValidPromoCodeFormat())
        {
            errors ??= [];
            errors.Add(DiscountErrors.InvalidPromoCode);
        }

        if (discountPercent is < 1 or > 100)
        {
            errors ??= [];
            errors.Add(DiscountErrors.InvalidDiscountPercent);
        }

        if (maxDiscountAmount.HasValue && maxDiscountAmount.Value <= 0m)
        {
            errors ??= [];
            errors.Add(DiscountErrors.InvalidMaxDiscountAmount);
        }

        if (maxUses < 1)
        {
            errors ??= [];
            errors.Add(DiscountErrors.InvalidMaxUses);
        }

        if (expiresAtUtc <= utcNow)
        {
            errors ??= [];
            errors.Add(DiscountErrors.ExpiryMustBeInFuture);
        }

        if (errors is not null)
        {
            return errors.Count == 1 ? errors[0] : new ValidationError(errors);
        }

        var roundedMaxAmount = maxDiscountAmount.HasValue
            ? Math.Round(maxDiscountAmount.Value, 2)
            : (decimal?)null;

        var promo = new PromoCode(
            normalizedCode,
            discountPercent,
            roundedMaxAmount,
            maxUses,
            targetUserId,
            expiresAtUtc,
            utcNow);

        promo.AddDomainEvent(new PromoCodeCreatedDomainEvent(
            promo.Id,
            promo.Code,
            promo.DiscountPercent,
            promo.TargetUserId,
            promo.ExpiresAtUtc,
            utcNow));

        return promo;
    }

    public bool IsValidAt(DateTime utcNow) =>
        IsActive && UsedCount < MaxUses && ExpiresAtUtc > utcNow;

    public Result ValidateForUser(Guid userId, DateTime utcNow) =>
        ValidateEligibility(IsActive, ExpiresAtUtc, UsedCount, MaxUses, TargetUserId, userId, utcNow);

    public Result<decimal> CalculateDiscountAmount(decimal originalPrice) =>
        CalculateDiscount(originalPrice, DiscountPercent, MaxDiscountAmount);

    public static Result ValidateEligibility(
        bool isActive,
        DateTime expiresAtUtc,
        int usedCount,
        int maxUses,
        Guid? targetUserId,
        Guid userId,
        DateTime utcNow)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        if (!isActive)
            return DiscountErrors.PromoCodeInactive;

        if (expiresAtUtc <= utcNow)
            return DiscountErrors.PromoCodeExpired;

        if (usedCount >= maxUses)
            return DiscountErrors.PromoCodeUsageLimitReached;

        if (targetUserId.HasValue && targetUserId.Value != userId)
            return DiscountErrors.NotEligibleForPromoCode;

        return Result.Success();
    }

    public static Result<decimal> CalculateDiscount(
        decimal originalPrice,
        int discountPercent,
        decimal? maxDiscountAmount)
    {
        if (originalPrice < 0m)
            return DiscountErrors.InvalidOriginalPrice;

        if (originalPrice == 0m)
            return 0m;

        var discount = Math.Round(originalPrice * discountPercent / 100m, 2);

        if (maxDiscountAmount.HasValue && discount > maxDiscountAmount.Value)
        {
            discount = maxDiscountAmount.Value;
        }

        return Math.Min(discount, originalPrice);
    }

    public Result TryConsume(Guid userId, DateTime utcNow)
    {
        var validation = ValidateForUser(userId, utcNow);
        if (validation.IsFailure)
            return validation.Error;

        UsedCount++;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new PromoCodeConsumedDomainEvent(Id, Code, userId, UsedCount, utcNow));
        return Result.Success();
    }

    public void Deactivate(DateTime utcNow)
    {
        if (!IsActive)
            return;

        IsActive = false;
        UpdatedAtUtc = utcNow;
    }
}