using Ekip.Domain.Base;

namespace Ekip.Domain.Events.AI;

public sealed record AiConversationDeletedDomainEvent(
    Guid ConversationId,
    Guid UserId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);