using Ekip.Domain.Base;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Events.Messaging;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.Ekip;
using Ekip.Domain.ValueObjects.Messaging;

namespace Ekip.Domain.Entities.Messaging;

public class ChatMessage : BaseEntity, IAggregateRoot, IAuditableEntity, ISoftDeletable
{
    public const int MaxContentLength = 4000;

    public Guid ConversationId { get; private set; }
    public Guid SenderId { get; private set; }
    public Guid? ReplyToMessageId { get; private set; }
    public ChatMessageType Type { get; private set; }
    public string? ContentText { get; private set; }
    public ChatAttachment? Attachment { get; private set; }
    public GeoLocation? Location { get; private set; }
    public Guid? ReferencedEntityId { get; private set; }
    public bool IsEdited { get; private set; }
    public bool IsPinned { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }

    private ChatMessage() { }

    private ChatMessage(
        Guid idempotencyKey,
        Guid conversationId,
        Guid senderId,
        ChatMessageType type,
        string? contentText,
        ChatAttachment? attachment,
        GeoLocation? location,
        Guid? referencedEntityId,
        Guid? replyToMessageId,
        DateTime createdAtUtc)
    {
        IdempotencyKey = idempotencyKey;
        ConversationId = conversationId;
        SenderId = senderId;
        Type = type;
        ContentText = contentText;
        Attachment = attachment;
        Location = location;
        ReferencedEntityId = referencedEntityId;
        ReplyToMessageId = replyToMessageId;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<ChatMessage> Create(
        Guid idempotencyKey,
        Guid conversationId,
        Guid senderId,
        ChatMessageType type,
        DateTime utcNow,
        string? contentText = null,
        ChatAttachment? attachment = null,
        GeoLocation? location = null,
        Guid? referencedEntityId = null,
        Guid? replyToMessageId = null)
    {
        if (idempotencyKey == Guid.Empty) throw new ArgumentException("IdempotencyKey cannot be empty.", nameof(idempotencyKey));
        if (conversationId == Guid.Empty) throw new ArgumentException("ConversationId cannot be empty.", nameof(conversationId));
        if (senderId == Guid.Empty) throw new ArgumentException("SenderId cannot be empty.", nameof(senderId));

        if (!Enum.IsDefined(type))
            return MessagingErrors.InvalidMessageType;

        if (replyToMessageId.HasValue && replyToMessageId.Value == Guid.Empty)
            return MessagingErrors.InvalidReplyMessageId;

        var normalizedText = string.IsNullOrWhiteSpace(contentText) ? null : contentText.Trim();
        if (normalizedText is { Length: > MaxContentLength })
            return MessagingErrors.InvalidMessageContent;

        switch (type)
        {
            case ChatMessageType.Text:
            case ChatMessageType.SystemEvent:
                if (normalizedText is null)
                    return MessagingErrors.InvalidMessageContent;
                if (attachment is not null)
                    return MessagingErrors.AttachmentNotAllowedForMessageType;
                if (location is not null)
                    return MessagingErrors.LocationNotAllowedForMessageType;
                if (referencedEntityId.HasValue)
                    return MessagingErrors.ReferencedEntityNotAllowed;
                break;

            case ChatMessageType.Image:
            case ChatMessageType.Video:
            case ChatMessageType.Voice:
            case ChatMessageType.Audio:
            case ChatMessageType.File:
                if (attachment is null)
                    return MessagingErrors.AttachmentRequiredForMediaMessage;
                if (location is not null)
                    return MessagingErrors.LocationNotAllowedForMessageType;
                if (referencedEntityId.HasValue)
                    return MessagingErrors.ReferencedEntityNotAllowed;
                break;

            case ChatMessageType.Location:
                if (location is null)
                    return MessagingErrors.LocationRequiredForLocationMessage;
                if (attachment is not null)
                    return MessagingErrors.AttachmentNotAllowedForMessageType;
                if (referencedEntityId.HasValue)
                    return MessagingErrors.ReferencedEntityNotAllowed;
                break;

            case ChatMessageType.Poll:
            case ChatMessageType.SharedEkip:
                if (!referencedEntityId.HasValue || referencedEntityId.Value == Guid.Empty)
                    return MessagingErrors.ReferencedEntityRequired;
                if (attachment is not null)
                    return MessagingErrors.AttachmentNotAllowedForMessageType;
                if (location is not null)
                    return MessagingErrors.LocationNotAllowedForMessageType;
                break;
        }

        var message = new ChatMessage(
            idempotencyKey,
            conversationId,
            senderId,
            type,
            normalizedText,
            attachment,
            location,
            referencedEntityId,
            replyToMessageId,
            utcNow);

        message.AddDomainEvent(new ChatMessageSentDomainEvent(
            message.Id,
            message.ConversationId,
            message.SenderId,
            message.Type,
            message.GetPreviewText(),
            utcNow));

        return message;
    }

    public Result EditContent(Guid editorUserId, string newContentText, DateTime utcNow)
    {
        if (editorUserId == Guid.Empty)
            throw new ArgumentException("EditorUserId cannot be empty.", nameof(editorUserId));

        if (IsDeleted)
            return MessagingErrors.MessageAlreadyDeleted;

        if (editorUserId != SenderId)
            return MessagingErrors.UnauthorizedMessageEdit;

        if (Type is ChatMessageType.Location or ChatMessageType.Poll or ChatMessageType.SharedEkip or ChatMessageType.SystemEvent)
            return MessagingErrors.MessageTypeNotEditable;

        var normalizedText = string.IsNullOrWhiteSpace(newContentText) ? null : newContentText.Trim();
        if (normalizedText is null || normalizedText.Length > MaxContentLength)
            return MessagingErrors.InvalidMessageContent;

        ContentText = normalizedText;
        IsEdited = true;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new ChatMessageEditedDomainEvent(Id, ConversationId, editorUserId, utcNow));
        return Result.Success();
    }

    public Result Pin(DateTime utcNow)
    {
        if (IsDeleted)
            return MessagingErrors.MessageAlreadyDeleted;

        if (IsPinned)
            return Result.Success();

        IsPinned = true;
        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public Result Unpin(DateTime utcNow)
    {
        if (IsDeleted)
            return MessagingErrors.MessageAlreadyDeleted;

        if (!IsPinned)
            return Result.Success();

        IsPinned = false;
        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public Result SoftDelete(Guid actorUserId, DateTime utcNow, bool canDeleteOthers = false)
    {
        if (actorUserId == Guid.Empty)
            throw new ArgumentException("ActorUserId cannot be empty.", nameof(actorUserId));

        if (IsDeleted)
            return MessagingErrors.MessageAlreadyDeleted;

        if (actorUserId != SenderId && !canDeleteOthers)
            return MessagingErrors.UnauthorizedMessageDelete;

        IsDeleted = true;
        IsPinned = false;
        DeletedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new ChatMessageDeletedDomainEvent(Id, ConversationId, actorUserId, utcNow));
        return Result.Success();
    }

    public string GetPreviewText(int maxLength = Conversation.MaxPreviewLength)
    {
        if (!string.IsNullOrWhiteSpace(ContentText))
        {
            return ContentText.Length <= maxLength
                ? ContentText
                : ContentText[..maxLength];
        }

        return Type switch
        {
            ChatMessageType.Image => "[Image]",
            ChatMessageType.Video => "[Video]",
            ChatMessageType.Voice => "[Voice]",
            ChatMessageType.Audio => "[Audio]",
            ChatMessageType.File => "[File]",
            ChatMessageType.Location => "[Location]",
            ChatMessageType.Poll => "[Poll]",
            ChatMessageType.SharedEkip => "[Shared Ekip]",
            _ => string.Empty
        };
    }
}