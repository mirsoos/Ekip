using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Admin;

public sealed record AdminTokenReuseDetectedDomainEvent(
    Guid SessionId,
    Guid AdminId,
    string IpAddress,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);