using Ekip.Domain.Enums.Messaging;

namespace Ekip.Application.DTOs.Messaging;
public sealed record ChatMessageItemDto(
    Guid Id,
    Guid ConversationId,
    Guid SenderId,
    string SenderUsername,
    string SenderFirstName,
    string SenderLastName,
    Guid? SenderAvatarAssetId,
    Guid? ReplyToMessageId,
    ChatMessageType Type,
    string? ContentText,
    ChatAttachmentDto? Attachment,
    double? Latitude,
    double? Longitude,
    Guid? ReferencedEntityId,
    bool IsEdited,
    bool IsPinned,
    bool IsMine,
    DateTime CreatedAtUtc);