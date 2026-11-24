using Ekip.Domain.Base;
using Ekip.Domain.Enums.User;

namespace Ekip.Domain.Events.User;

public sealed record UserSessionRevokedDomainEvent(
    Guid SessionId,
    Guid UserId,
    SessionRevokeReason Reason,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);