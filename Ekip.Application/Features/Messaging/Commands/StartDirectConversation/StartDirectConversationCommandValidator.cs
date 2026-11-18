using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Messaging.Commands.StartDirectConversation;

public sealed class StartDirectConversationCommandValidator : AbstractValidator<StartDirectConversationCommand>
{
    public StartDirectConversationCommandValidator()
    {
        RuleFor(x => x.RequesterId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.TargetUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId)
            .NotEqual(x => x.RequesterId)
            .WithError(MessagingErrors.CannotChatWithSelf);
    }
}