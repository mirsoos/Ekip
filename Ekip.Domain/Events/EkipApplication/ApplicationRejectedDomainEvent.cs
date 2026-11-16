using Ekip.Domain.Base;

namespace Ekip.Domain.Events.EkipApplication;

public sealed record ApplicationRejectedDomainEvent(
    Guid ApplicationId,
    Guid EkipId,
    Guid ApplicantId,
    string? Reason,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);