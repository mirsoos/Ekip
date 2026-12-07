using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Gamification;

public sealed record MissionCompletedDomainEvent(
    Guid UserId,
    Guid MissionId,
    string PeriodKey,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);
