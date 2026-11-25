using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Trend;
using FluentValidation;

namespace Ekip.Application.Features.Trend.Queries.GetCityTrends;

public sealed class GetCityTrendsQueryValidator : AbstractValidator<GetCityTrendsQuery>
{
    public GetCityTrendsQueryValidator()
    {
        RuleFor(x => x.CityId)
            .NotEmpty()
            .WithError(TrendErrors.InvalidCityId);

        RuleFor(x => x.Type)
            .IsInEnum()
            .WithError(TrendErrors.InvalidTrendType)
            .When(x => x.Type.HasValue);

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, 50)
            .WithError(TrendErrors.InvalidLimit);
    }
}