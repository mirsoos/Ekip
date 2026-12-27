namespace Ekip.Application.DTOs.Billing;
public sealed record MySubscriptionResultDto(
    bool HasSubscription,
    MySubscriptionDto? Subscription);