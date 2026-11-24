using Ekip.Domain.Base;

namespace Ekip.Domain.Events.User;

public sealed record UserTokenReuseDetectedDomainEvent(
    Guid SessionId,
    Guid UserId,
    string? IpAddress,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);