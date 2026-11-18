using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Messaging.Commands.DeleteChatMessage;

public sealed class DeleteChatMessageCommandValidator : AbstractValidator<DeleteChatMessageCommand>
{
    public DeleteChatMessageCommandValidator()
    {
        RuleFor(x => x.ActorUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.MessageId)
            .NotEmpty()
            .WithError(MessagingErrors.InvalidMessageId);
    }
}