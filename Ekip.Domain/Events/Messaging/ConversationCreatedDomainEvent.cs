using Ekip.Domain.Base;
using Ekip.Domain.Enums.Messaging;

namespace Ekip.Domain.Events.Messaging;

public sealed record ConversationCreatedDomainEvent(
    Guid ConversationId,
    ConversationType ConversationType,
    Guid? EkipId,
    Guid? ParticipantOneId,
    Guid? ParticipantTwoId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);