using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Support;
public sealed record TicketClosedDomainEvent(
    Guid TicketId,
    Guid UserId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);