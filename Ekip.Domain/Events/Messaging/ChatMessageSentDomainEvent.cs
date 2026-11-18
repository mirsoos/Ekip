using Ekip.Domain.Base;
using Ekip.Domain.Enums.Messaging;

namespace Ekip.Domain.Events.Messaging;

public sealed record ChatMessageSentDomainEvent(
    Guid MessageId,
    Guid ConversationId,
    Guid SenderId,
    ChatMessageType Type,
    string PreviewText,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);