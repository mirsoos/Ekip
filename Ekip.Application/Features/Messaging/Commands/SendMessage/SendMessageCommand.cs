using Ekip.Application.Contracts;
using Ekip.Domain.Enums.Messaging;

namespace Ekip.Application.Features.Messaging.Commands.SendMessage;

public sealed record ChatAttachmentInput(
    Guid AssetId,
    string FileName,
    string MimeType,
    long FileSizeBytes,
    int? DurationSeconds = null,
    int? Width = null,
    int? Height = null);

public sealed record GeoLocationInput(
    double Latitude,
    double Longitude);

public sealed record SendMessageCommand(
    Guid IdempotencyKey,
    Guid SenderId,
    Guid ConversationId,
    ChatMessageType Type,
    string? ContentText = null,
    ChatAttachmentInput? Attachment = null,
    GeoLocationInput? Location = null,
    Guid? ReferencedEntityId = null,
    Guid? ReplyToMessageId = null) : ICommand<Guid>;