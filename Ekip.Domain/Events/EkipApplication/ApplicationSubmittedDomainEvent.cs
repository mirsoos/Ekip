using Ekip.Domain.Base;
using Ekip.Domain.Enums.Ekip;

namespace Ekip.Domain.Events.EkipApplication;

public sealed record ApplicationSubmittedDomainEvent(
    Guid ApplicationId,
    Guid EkipId,
    Guid ApplicantId,
    EkipComposition JoinType,
    int PartySize,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);