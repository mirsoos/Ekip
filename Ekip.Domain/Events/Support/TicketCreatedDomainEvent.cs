using Ekip.Domain.Base;
using Ekip.Domain.Enums.Support;

namespace Ekip.Domain.Events.Support;
public sealed record TicketCreatedDomainEvent(
    Guid TicketId,
    Guid UserId,
    TicketCategory Category,
    TicketPriority Priority,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);