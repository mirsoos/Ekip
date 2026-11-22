using Ekip.Application.Extensions;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.AI.Commands.StartAiConversation;

public sealed class StartAiConversationCommandValidator : AbstractValidator<StartAiConversationCommand>
{
    public StartAiConversationCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.ContextMode)
            .IsInEnum()
            .WithError(AiErrors.InvalidContextMode);

        RuleFor(x => x.Title)
            .MaximumLength(AIConversation.MaxTitleLength)
            .WithError(AiErrors.InvalidConversationTitle)
            .When(x => !string.IsNullOrWhiteSpace(x.Title));
    }
}