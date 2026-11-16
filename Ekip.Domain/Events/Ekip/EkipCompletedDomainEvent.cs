using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Ekip;

public sealed record EkipCompletedDomainEvent(
    Guid EkipId,
    Guid CreatorId,
    Guid? RecurringEkipId,
    Guid CityId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);