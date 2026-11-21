using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Discount;

public static class DiscountErrors
{
    public static readonly Error InvalidPromoCode = Error.Validation(
        "DISCOUNT.INVALID_CODE",
        "Promo code must be between 3 and 50 alphanumeric characters (letters, digits, '_' or '-').");

    public static readonly Error InvalidDiscountPercent = Error.Validation(
        "DISCOUNT.INVALID_PERCENT",
        "Discount percentage must be between 1 and 100.");

    public static readonly Error InvalidMaxDiscountAmount = Error.Validation(
        "DISCOUNT.INVALID_MAX_AMOUNT",
        "Maximum discount amount must be greater than zero when provided.");

    public static readonly Error InvalidMaxUses = Error.Validation(
        "DISCOUNT.INVALID_MAX_USES",
        "Maximum uses count must be at least 1.");

    public static readonly Error ExpiryMustBeInFuture = Error.Validation(
        "DISCOUNT.EXPIRY_MUST_BE_IN_FUTURE",
        "Promo code expiration date must be in the future.");

    public static readonly Error InvalidOriginalPrice = Error.Validation(
        "DISCOUNT.INVALID_ORIGINAL_PRICE",
        "Original price cannot be negative.");

    public static readonly Error PromoCodeNotFound = Error.NotFound(
        "DISCOUNT.NOT_FOUND",
        "The specified promo code was not found.");

    public static readonly Error PromoCodeInactive = Error.Conflict(
        "DISCOUNT.INACTIVE",
        "This promo code is no longer active.");

    public static readonly Error PromoCodeExpired = Error.Conflict(
        "DISCOUNT.EXPIRED",
        "This promo code has expired.");

    public static readonly Error PromoCodeUsageLimitReached = Error.Conflict(
        "DISCOUNT.USAGE_LIMIT_REACHED",
        "This promo code has reached its maximum usage limit.");

    public static readonly Error NotEligibleForPromoCode = Error.Forbidden(
        "DISCOUNT.NOT_ELIGIBLE",
        "This promo code is exclusive to another user.");

    public static readonly Error DuplicatePromoCode = Error.Conflict(
        "DISCOUNT.DUPLICATE_CODE",
        "A promo code with this code already exists.");
}