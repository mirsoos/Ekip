using Ekip.Application.Extensions;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.AI.Commands.DeleteAiConversation;

public sealed class DeleteAiConversationCommandValidator : AbstractValidator<DeleteAiConversationCommand>
{
    public DeleteAiConversationCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.ConversationId)
            .NotEmpty()
            .WithError(AiErrors.InvalidConversationId);
    }
}