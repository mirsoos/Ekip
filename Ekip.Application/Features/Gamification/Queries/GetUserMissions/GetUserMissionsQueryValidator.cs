using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Gamification.Queries.GetUserMissions;

public sealed class GetUserMissionsQueryValidator : AbstractValidator<GetUserMissionsQuery>
{
    public GetUserMissionsQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}
