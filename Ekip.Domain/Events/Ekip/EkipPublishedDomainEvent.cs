using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Ekip;

public sealed record EkipPublishedDomainEvent(
    Guid EkipId,
    Guid CityId,
    DateTime EventDateTimeUtc,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);