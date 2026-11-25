using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Trend;
using Ekip.Domain.Errors.Trend;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Trend.Commands.RefreshCityTrends;

internal sealed class RefreshCityTrendsCommandHandler(
    ITrendRepository trendRepository,
    ICityTrendCalculationProcessor trendProcessor) : ICommandHandler<RefreshCityTrendsCommand, int>
{
    public async Task<Result<int>> Handle(
        RefreshCityTrendsCommand request,
        CancellationToken cancellationToken)
    {
        if (!await trendRepository.CityExistsAndActiveAsync(request.CityId, cancellationToken))
            return TrendErrors.CityNotFound;

        var generatedCount = await trendProcessor.RecalculateCityTrendsAsync(
            request.CityId,
            cancellationToken);

        return Result.Success(generatedCount);
    }
}