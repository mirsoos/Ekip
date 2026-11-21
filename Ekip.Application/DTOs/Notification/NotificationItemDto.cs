using Ekip.Domain.Enums.Notification;

namespace Ekip.Application.DTOs.Notification;

public sealed record NotificationItemDto(
    Guid Id,
    Guid RecipientId,
    Guid? ActorId,
    NotificationType Type,
    string Title,
    string Body,
    Guid? ReferenceEntityId,
    string? DeepLink,
    bool IsRead,
    DateTime? ReadAtUtc,
    DateTime CreatedAtUtc);