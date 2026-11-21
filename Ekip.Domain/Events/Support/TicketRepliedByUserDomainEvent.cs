using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Support;
public sealed record TicketRepliedByUserDomainEvent(
    Guid TicketId,
    Guid MessageId,
    Guid UserId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);