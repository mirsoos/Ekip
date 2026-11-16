using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Ekip;

public sealed record MemberLeftDomainEvent(
    Guid MemberId,
    Guid EkipId,
    Guid UserId,
    bool IsLateLeave,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);