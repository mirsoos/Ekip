using Ekip.Domain.Base;
using Ekip.Domain.Enums.Ekip;

namespace Ekip.Domain.Events.Ekip;

public sealed record RecurringEkipCreatedDomainEvent(
    Guid RecurringEkipId,
    Guid CreatorId,
    Guid SourceEkipId,
    RecurrenceFrequency Frequency,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);