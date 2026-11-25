using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Trend;
using FluentValidation;

namespace Ekip.Application.Features.Trend.Queries.GetPopularSearchQueries;

public sealed class GetPopularSearchQueriesQueryValidator : AbstractValidator<GetPopularSearchQueriesQuery>
{
    public GetPopularSearchQueriesQueryValidator()
    {
        RuleFor(x => x.CityId)
            .NotEmpty()
            .WithError(TrendErrors.InvalidCityId);

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, 50)
            .WithError(TrendErrors.InvalidLimit);
    }
}