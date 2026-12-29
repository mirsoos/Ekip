using Ekip.Domain.Base;
using Ekip.Domain.Enums.Notification;

namespace Ekip.Domain.Events.Notification;

public sealed record NotificationCreatedDomainEvent(
    Guid NotificationId,
    Guid RecipientId,
    NotificationType Type,
    string Title,
    string Body,
    Guid? ActorId,
    Guid? ReferenceEntityId,
    string? DeepLink,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);