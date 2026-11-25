using Ekip.Application.DTOs.Trend;
using Ekip.Domain.Enums.Trend;

namespace Ekip.Application.Interfaces.Queries.Trend;

public interface ITrendQueries
{
    Task<IReadOnlyList<CityTrendItemDto>> GetLatestCityTrendsAsync(
        Guid cityId,
        TrendType? type,
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PopularSearchQueryDto>> GetPopularSearchQueriesAsync(
        Guid cityId,
        DateTime sinceUtc,
        int limit,
        CancellationToken cancellationToken = default);
}