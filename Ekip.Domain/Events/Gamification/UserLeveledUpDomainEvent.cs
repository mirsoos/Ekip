using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Gamification;
public sealed record UserLeveledUpDomainEvent(
    Guid UserId,
    int OldLevel,
    int NewLevel,
    int TotalXp,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);