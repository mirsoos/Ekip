using Ekip.Application.Extensions;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.AI.Queries.GetUserAiConversations;

public sealed class GetUserAiConversationsQueryValidator : AbstractValidator<GetUserAiConversationsQuery>
{
    public GetUserAiConversationsQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(AiErrors.InvalidPageSize);
    }
}