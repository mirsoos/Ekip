using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Queries.GetUserFriends;

public sealed class GetUserFriendsQueryValidator : AbstractValidator<GetUserFriendsQuery>
{
    public GetUserFriendsQueryValidator()
    {
        RuleFor(x => x.ViewerUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.TargetUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Search)
            .MaximumLength(100)
            .When(x => x.Search is not null);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50);
    }
}
