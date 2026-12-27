using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.EkipApplication;
using FluentValidation;

namespace Ekip.Application.Features.EkipApplication.Queries.GetEkipApplications;

public sealed class GetEkipApplicationsQueryValidator : AbstractValidator<GetEkipApplicationsQuery>
{
    public GetEkipApplicationsQueryValidator()
    {
        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidEkipId);

        RuleFor(x => x.ViewerUserId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidUserId);

        RuleFor(x => x.StatusFilter)
            .IsInEnum()
            .When(x => x.StatusFilter.HasValue)
            .WithError(EkipApplicationErrors.InvalidStatusTransition);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(EkipErrors.InvalidPageSize);
    }
}