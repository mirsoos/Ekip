using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Trend;
using FluentValidation;

namespace Ekip.Application.Features.Trend.Commands.LogSearchQuery;

public sealed class LogSearchQueryCommandValidator : AbstractValidator<LogSearchQueryCommand>
{
    public LogSearchQueryCommandValidator()
    {
        RuleFor(x => x.CityId)
            .NotEmpty()
            .WithError(TrendErrors.InvalidCityId);

        RuleFor(x => x.Query)
            .NotEmpty()
            .MinimumLength(2)
            .MaximumLength(200)
            .WithError(TrendErrors.InvalidSearchQuery);

        RuleFor(x => x.ResultsCount)
            .GreaterThanOrEqualTo(0)
            .WithError(TrendErrors.InvalidResultsCount);
    }
}