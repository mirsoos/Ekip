using Ekip.Domain.Base;

namespace Ekip.Domain.Events.AI;

public sealed record AiMessageExchangedDomainEvent(
    Guid ConversationId,
    Guid UserId,
    Guid UserMessageId,
    Guid AssistantMessageId,
    int TokensUsed,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);