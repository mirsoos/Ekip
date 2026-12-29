using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Queries.GetMyAccountOverview;

public sealed class GetMyAccountOverviewQueryValidator : AbstractValidator<GetMyAccountOverviewQuery>
{
    public GetMyAccountOverviewQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}