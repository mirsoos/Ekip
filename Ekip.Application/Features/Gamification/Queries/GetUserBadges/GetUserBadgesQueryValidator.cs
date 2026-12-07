using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Gamification.Queries.GetUserBadges;

public sealed class GetUserBadgesQueryValidator : AbstractValidator<GetUserBadgesQuery>
{
    public GetUserBadgesQueryValidator()
    {
        RuleFor(x => x.ViewerUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.TargetUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}
