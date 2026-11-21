using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Discount;
public sealed record PromoCodeCreatedDomainEvent(
    Guid PromoCodeId,
    string Code,
    int DiscountPercent,
    Guid? TargetUserId,
    DateTime ExpiresAtUtc,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);