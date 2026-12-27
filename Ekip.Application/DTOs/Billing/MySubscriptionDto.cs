namespace Ekip.Application.DTOs.Billing;
public sealed record MySubscriptionDto(
    Guid PlanId,
    string PlanCode,
    string PlanTitle,
    decimal PriceAmount,
    string PriceCurrency,
    int DurationDays,
    DateTime StartsAtUtc,
    DateTime? ExpiresAtUtc,
    bool IsActive,
    PlanEntitlementsDto Entitlements,
    int AiQuotaUsed,
    int AiQuotaLimit,
    DateTime? AiQuotaResetAtUtc);