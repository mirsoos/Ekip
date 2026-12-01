using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Queries.GetLinkedOAuthProviders;

public sealed class GetLinkedOAuthProvidersQueryValidator
    : AbstractValidator<GetLinkedOAuthProvidersQuery>
{
    public GetLinkedOAuthProvidersQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}