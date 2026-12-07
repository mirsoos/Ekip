using Ekip.Domain.Base;
using Ekip.Domain.Enums.Gamification;

namespace Ekip.Domain.Events.Gamification;

public sealed record ReputationEventAppliedDomainEvent(
    Guid UserId,
    ReputationEventType EventType,
    int CurrentLevel,
    int EventCount,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);
