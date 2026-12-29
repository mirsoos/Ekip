using Ekip.Domain.Enums.Notification;

namespace Ekip.Application.DTOs.Realtime;
public sealed record RealtimeNotificationPayload(
    Guid Id,
    NotificationType Type,
    string Title,
    string Body,
    Guid? ActorId,
    Guid? ReferenceEntityId,
    string? DeepLink,
    DateTime CreatedAtUtc);