using Ekip.Domain.Enums.Messaging;

namespace Ekip.Application.DTOs.Messaging;

public sealed record ConversationListItemDto(
    Guid Id,
    ConversationType ConversationType,
    Guid? EkipId,
    string DisplayName,
    Guid? AvatarAssetId,
    string? LastMessagePreview,
    DateTime? LastMessageAtUtc,
    DateTime LastActivityAtUtc,
    int UnreadCount,
    bool IsMuted,
    Guid? ThemeAssetId = null);