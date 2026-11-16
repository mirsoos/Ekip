using Ekip.Domain.Base;

namespace Ekip.Domain.Events.EkipApplication;

public sealed record ApplicationInvalidatedByCompanionDomainEvent(
    Guid ApplicationId,
    Guid EkipId,
    Guid ApplicantId,
    Guid CompanionUserId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);