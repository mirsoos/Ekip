namespace Ekip.Application.DTOs.Billing;
public sealed record SubscriptionPlanDto(
    Guid PlanId,
    string Code,
    string Title,
    decimal PriceAmount,
    string PriceCurrency,
    int DurationDays,
    PlanEntitlementsDto Entitlements,
    DateTime CreatedAtUtc);