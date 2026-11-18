using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Messaging;

public sealed record ChatMessageEditedDomainEvent(
    Guid MessageId,
    Guid ConversationId,
    Guid EditorUserId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);