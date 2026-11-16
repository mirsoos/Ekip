using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Ekip;

public sealed record RecurringEkipDeactivatedDomainEvent(
    Guid RecurringEkipId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);