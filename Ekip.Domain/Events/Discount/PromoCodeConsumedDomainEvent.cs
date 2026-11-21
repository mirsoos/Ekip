using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Discount;
public sealed record PromoCodeConsumedDomainEvent(
    Guid PromoCodeId,
    string Code,
    Guid UserId,
    int UsedCountAfter,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);