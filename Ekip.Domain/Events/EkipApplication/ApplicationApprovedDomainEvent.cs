using Ekip.Domain.Base;

namespace Ekip.Domain.Events.EkipApplication;

public sealed record ApplicationApprovedDomainEvent(
    Guid ApplicationId,
    Guid EkipId,
    Guid ApplicantId,
    int PartySize,
    IReadOnlyCollection<Guid> CompanionUserIds,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);