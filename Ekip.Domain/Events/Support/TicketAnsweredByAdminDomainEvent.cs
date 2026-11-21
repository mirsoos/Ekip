using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Support;
public sealed record TicketAnsweredByAdminDomainEvent(
    Guid TicketId,
    Guid MessageId,
    Guid UserId,
    Guid AdminId,
    string Subject,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);