using Ekip.Domain.Enums.Notification;

namespace Ekip.Application.DTOs.Realtime;
public sealed record PushMessagePayload(
    string DeviceToken,
    string Title,
    string Body,
    NotificationType Type,
    Guid? ReferenceEntityId,
    string? DeepLink);