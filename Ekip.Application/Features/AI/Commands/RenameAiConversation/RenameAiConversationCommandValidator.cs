using Ekip.Application.Extensions;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.AI.Commands.RenameAiConversation;

public sealed class RenameAiConversationCommandValidator : AbstractValidator<RenameAiConversationCommand>
{
    public RenameAiConversationCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.ConversationId)
            .NotEmpty()
            .WithError(AiErrors.InvalidConversationId);

        RuleFor(x => x.Title)
            .NotEmpty().WithError(AiErrors.InvalidConversationTitle)
            .MaximumLength(AIConversation.MaxTitleLength).WithError(AiErrors.InvalidConversationTitle);
    }
}