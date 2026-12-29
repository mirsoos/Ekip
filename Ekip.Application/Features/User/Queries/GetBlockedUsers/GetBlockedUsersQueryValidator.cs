using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Queries.GetBlockedUsers;

public sealed class GetBlockedUsersQueryValidator : AbstractValidator<GetBlockedUsersQuery>
{
    public GetBlockedUsersQueryValidator()
    {
        RuleFor(x => x.BlockerUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50);
    }
}