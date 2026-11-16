using Ekip.Domain.Base;
using Ekip.Domain.Enums.User;

namespace Ekip.Domain.Events.User;
public sealed record UserRelationChangedDomainEvent(
    Guid RelationId,
    Guid RequesterId,
    Guid ReceiverId,
    UserRelationStatus Status,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);