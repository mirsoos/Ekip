using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Ekip;

public sealed record MemberKickedDomainEvent(
    Guid MemberId,
    Guid EkipId,
    Guid UserId,
    Guid KickedByUserId,
    string Reason,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);