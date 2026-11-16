using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Ekip;

public sealed record EkipCreatedDomainEvent(
    Guid EkipId,
    Guid CreatorId,
    Guid CityId,
    DateTime EventDateTimeUtc,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);