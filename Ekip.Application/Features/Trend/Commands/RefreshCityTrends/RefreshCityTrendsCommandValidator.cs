using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Trend;
using FluentValidation;

namespace Ekip.Application.Features.Trend.Commands.RefreshCityTrends;

public sealed class RefreshCityTrendsCommandValidator : AbstractValidator<RefreshCityTrendsCommand>
{
    public RefreshCityTrendsCommandValidator()
    {
        RuleFor(x => x.CityId)
            .NotEmpty()
            .WithError(TrendErrors.InvalidCityId);
    }
}