using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Queries.SearchUsers;

public sealed class SearchUsersQueryValidator : AbstractValidator<SearchUsersQuery>
{
    public SearchUsersQueryValidator()
    {
        RuleFor(x => x.ViewerUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Query)
            .MaximumLength(50)
            .When(x => x.Query is not null)
            .WithError(UserErrors.InvalidUsername);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50);
    }
}