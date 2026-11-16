using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Ekip;

public sealed record RecurringEkipOccurrenceSpawnedDomainEvent(
    Guid RecurringEkipId,
    Guid SourceEkipId,
    int OccurrenceNumber,
    DateTime NextEventDateTimeUtc,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);