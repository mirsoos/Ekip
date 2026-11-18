using Ekip.Application.Extensions;
using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Messaging.Commands.EditChatMessage;

public sealed class EditChatMessageCommandValidator : AbstractValidator<EditChatMessageCommand>
{
    public EditChatMessageCommandValidator()
    {
        RuleFor(x => x.EditorUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.MessageId)
            .NotEmpty()
            .WithError(MessagingErrors.InvalidMessageId);

        RuleFor(x => x.NewContentText)
            .NotEmpty()
            .MaximumLength(ChatMessage.MaxContentLength)
            .WithError(MessagingErrors.InvalidMessageContent);
    }
}