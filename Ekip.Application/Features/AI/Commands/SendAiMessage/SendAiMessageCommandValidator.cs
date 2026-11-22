using Ekip.Application.Extensions;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.AI.Commands.SendAiMessage;

public sealed class SendAiMessageCommandValidator : AbstractValidator<SendAiMessageCommand>
{
    public SendAiMessageCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.ConversationId)
            .NotEmpty()
            .WithError(AiErrors.InvalidConversationId);

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(AiErrors.InvalidIdempotencyKey);

        RuleFor(x => x.Content)
            .NotEmpty().WithError(AiErrors.InvalidMessageContent)
            .MaximumLength(AIMessage.MaxContentLength).WithError(AiErrors.InvalidMessageContent);
    }
}