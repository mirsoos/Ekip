using Ekip.Application.Extensions;
using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Errors.User;
using Ekip.Domain.ValueObjects.Messaging;
using FluentValidation;

namespace Ekip.Application.Features.Messaging.Commands.SendMessage;

public sealed class SendMessageCommandValidator : AbstractValidator<SendMessageCommand>
{
    public SendMessageCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(EkipErrors.InvalidIdempotencyKey);

        RuleFor(x => x.SenderId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.ConversationId)
            .NotEmpty()
            .WithError(MessagingErrors.InvalidConversationId);

        RuleFor(x => x.Type)
            .IsInEnum()
            .WithError(MessagingErrors.InvalidMessageType);

        RuleFor(x => x.ContentText)
            .MaximumLength(ChatMessage.MaxContentLength)
            .WithError(MessagingErrors.InvalidMessageContent)
            .When(x => !string.IsNullOrEmpty(x.ContentText));

        RuleFor(x => x.ReplyToMessageId)
            .NotEqual(Guid.Empty)
            .WithError(MessagingErrors.InvalidReplyMessageId)
            .When(x => x.ReplyToMessageId.HasValue);

        When(x => x.Attachment is not null, () =>
        {
            RuleFor(x => x.Attachment!.AssetId)
                .NotEmpty()
                .WithError(MessagingErrors.InvalidAttachmentAssetId);

            RuleFor(x => x.Attachment!.FileName)
                .NotEmpty()
                .MaximumLength(255)
                .WithError(MessagingErrors.InvalidAttachmentFileName);

            RuleFor(x => x.Attachment!.MimeType)
                .NotEmpty()
                .Must(m => !string.IsNullOrWhiteSpace(m) && m.Contains('/'))
                .WithError(MessagingErrors.InvalidAttachmentMimeType);

            RuleFor(x => x.Attachment!.FileSizeBytes)
                .InclusiveBetween(1, ChatAttachment.MaxFileSizeBytes)
                .WithError(MessagingErrors.InvalidAttachmentFileSize);
        });

        When(x => x.Location is not null, () =>
        {
            RuleFor(x => x.Location!.Latitude)
                .InclusiveBetween(-90.0, 90.0)
                .Must(double.IsFinite)
                .WithError(LocationErrors.InvalidLatitude);

            RuleFor(x => x.Location!.Longitude)
                .InclusiveBetween(-180.0, 180.0)
                .Must(double.IsFinite)
                .WithError(LocationErrors.InvalidLongitude);
        });

        RuleFor(x => x.ReferencedEntityId)
            .NotEqual(Guid.Empty)
            .WithError(MessagingErrors.ReferencedEntityRequired)
            .When(x => x.ReferencedEntityId.HasValue);
    }
}