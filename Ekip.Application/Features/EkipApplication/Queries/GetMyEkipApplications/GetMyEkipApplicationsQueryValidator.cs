using Ekip.Application.Extensions;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.EkipApplication.Queries.GetMyEkipApplications;

public sealed class GetMyEkipApplicationsQueryValidator : AbstractValidator<GetMyEkipApplicationsQuery>
{
    public GetMyEkipApplicationsQueryValidator()
    {
        RuleFor(x => x.ApplicantUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.StatusFilter)
            .IsInEnum()
            .When(x => x.StatusFilter.HasValue)
            .WithError(EkipApplicationErrors.InvalidStatusTransition);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50);
    }
}