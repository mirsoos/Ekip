using Ekip.Application.Extensions;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.AI.Queries.GetAiConversationMessages;

public sealed class GetAiConversationMessagesQueryValidator : AbstractValidator<GetAiConversationMessagesQuery>
{
    public GetAiConversationMessagesQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.ConversationId)
            .NotEmpty()
            .WithError(AiErrors.InvalidConversationId);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(AiErrors.InvalidPageSize);
    }
}