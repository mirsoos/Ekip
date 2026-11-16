using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Ekip;

public sealed record EkipCanceledDomainEvent(
    Guid EkipId,
    Guid CreatorId,
    string Reason,
    bool IsLateCancellation,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);