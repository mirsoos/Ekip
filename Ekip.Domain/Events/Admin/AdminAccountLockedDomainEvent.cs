using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Admin;

public sealed record AdminAccountLockedDomainEvent(
    Guid AdminId,
    DateTime LockedUntilUtc,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);