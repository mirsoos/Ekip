using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Messaging;

public sealed record ChatMessageDeletedDomainEvent(
    Guid MessageId,
    Guid ConversationId,
    Guid ActorUserId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);