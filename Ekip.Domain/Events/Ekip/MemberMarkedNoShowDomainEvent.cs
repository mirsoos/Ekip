using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Ekip;

public sealed record MemberMarkedNoShowDomainEvent(
    Guid MemberId,
    Guid EkipId,
    Guid UserId,
    int TotalReports,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);