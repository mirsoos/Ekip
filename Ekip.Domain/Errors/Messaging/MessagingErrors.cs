using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Messaging;

public static class MessagingErrors
{
    public static readonly Error CannotChatWithSelf = Error.Validation(
        "MESSAGING.CANNOT_CHAT_WITH_SELF",
        "A user cannot create a direct conversation with themselves.");

    public static readonly Error InvalidAttachmentAssetId = Error.Validation(
        "MESSAGING.INVALID_ATTACHMENT_ASSET_ID",
        "Attachment MediaAssetId cannot be empty.");

    public static readonly Error InvalidAttachmentFileName = Error.Validation(
        "MESSAGING.INVALID_ATTACHMENT_FILE_NAME",
        "Attachment file name must be between 1 and 255 characters.");

    public static readonly Error InvalidAttachmentMimeType = Error.Validation(
        "MESSAGING.INVALID_ATTACHMENT_MIME_TYPE",
        "Attachment MIME type must be provided and valid.");

    public static readonly Error InvalidAttachmentFileSize = Error.Validation(
        "MESSAGING.INVALID_ATTACHMENT_FILE_SIZE",
        "Attachment file size must be between 1 byte and 100 MB.");

    public static readonly Error InvalidAttachmentDimensions = Error.Validation(
        "MESSAGING.INVALID_ATTACHMENT_DIMENSIONS",
        "Attachment duration, width, and height must be positive when provided.");

    public static readonly Error InvalidThemeAssetId = Error.Validation(
        "MESSAGING.INVALID_THEME_ASSET_ID",
        "Chat theme background asset ID cannot be empty.");

    public static readonly Error InvalidMessageType = Error.Validation(
        "MESSAGING.INVALID_MESSAGE_TYPE",
        "The specified chat message type is invalid.");

    public static readonly Error InvalidMessageContent = Error.Validation(
        "MESSAGING.INVALID_MESSAGE_CONTENT",
        "Message text content must be between 1 and 4000 characters.");

    public static readonly Error AttachmentRequiredForMediaMessage = Error.Validation(
        "MESSAGING.ATTACHMENT_REQUIRED",
        "A valid attachment is required for media and file message types.");

    public static readonly Error AttachmentNotAllowedForMessageType = Error.Validation(
        "MESSAGING.ATTACHMENT_NOT_ALLOWED",
        "Attachments are only allowed on media and file message types.");

    public static readonly Error LocationRequiredForLocationMessage = Error.Validation(
        "MESSAGING.LOCATION_REQUIRED",
        "A valid geographic location is required for location messages.");

    public static readonly Error LocationNotAllowedForMessageType = Error.Validation(
        "MESSAGING.LOCATION_NOT_ALLOWED",
        "Geographic location is only allowed on location message types.");

    public static readonly Error ReferencedEntityRequired = Error.Validation(
        "MESSAGING.REFERENCED_ENTITY_REQUIRED",
        "A valid referenced entity ID is required for shared ekip or poll messages.");

    public static readonly Error ReferencedEntityNotAllowed = Error.Validation(
        "MESSAGING.REFERENCED_ENTITY_NOT_ALLOWED",
        "Referenced entity ID is only allowed on shared ekip or poll message types.");

    public static readonly Error InvalidReplyMessageId = Error.Validation(
        "MESSAGING.INVALID_REPLY_MESSAGE_ID",
        "ReplyToMessageId cannot be an empty GUID when provided.");

    public static readonly Error MessageAlreadyDeleted = Error.Conflict(
        "MESSAGING.MESSAGE_ALREADY_DELETED",
        "The message has already been deleted.");

    public static readonly Error UnauthorizedMessageEdit = Error.Forbidden(
        "MESSAGING.UNAUTHORIZED_MESSAGE_EDIT",
        "Only the original sender can edit this message.");

    public static readonly Error MessageTypeNotEditable = Error.Validation(
        "MESSAGING.MESSAGE_TYPE_NOT_EDITABLE",
        "This message type does not support text editing.");

    public static readonly Error UnauthorizedMessageDelete = Error.Forbidden(
        "MESSAGING.UNAUTHORIZED_MESSAGE_DELETE",
        "You do not have permission to delete this message.");

    public static readonly Error ParticipantNotActive = Error.Conflict(
        "MESSAGING.PARTICIPANT_NOT_ACTIVE",
        "The participant is no longer active in this conversation.");

    public static readonly Error ConversationNotFound = Error.NotFound(
        "MESSAGING.CONVERSATION_NOT_FOUND",
        "The specified conversation was not found.");

    public static readonly Error MessageNotFound = Error.NotFound(
        "MESSAGING.MESSAGE_NOT_FOUND",
        "The specified chat message was not found.");

    public static readonly Error DirectChatBlocked = Error.Forbidden(
        "MESSAGING.DIRECT_CHAT_BLOCKED",
        "Cannot send messages because a block relation exists between the participants.");

    public static readonly Error InvalidConversationId = Error.Validation(
        "MESSAGING.INVALID_CONVERSATION_ID",
        "ConversationId is required and cannot be empty.");

    public static readonly Error InvalidMessageId = Error.Validation(
        "MESSAGING.INVALID_MESSAGE_ID",
        "MessageId is required and cannot be empty.");
}