using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Trend;
using Ekip.Domain.Entities.Trend;
using Ekip.Domain.Errors.Trend;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Trend.Commands.LogSearchQuery;

internal sealed class LogSearchQueryCommandHandler(
    ITrendRepository trendRepository,
    ISearchQueryAggregator searchAggregator,
    TimeProvider timeProvider) : ICommandHandler<LogSearchQueryCommand>
{
    public async Task<Result> Handle(
        LogSearchQueryCommand request,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var logResult = SearchQueryLog.Create(
            cityId: request.CityId,
            query: request.Query,
            resultsCount: request.ResultsCount,
            utcNow: utcNow,
            userId: request.UserId);

        if (logResult.IsFailure)
            return logResult.Error;

        if (!await trendRepository.CityExistsAndActiveAsync(request.CityId, cancellationToken))
            return TrendErrors.CityNotFound;

        if (request.ResultsCount > 0)
        {
            await searchAggregator.RecordSearchAsync(
                request.CityId,
                logResult.Value.NormalizedQuery,
                utcNow,
                cancellationToken);
        }

        return Result.Success();
    }
}