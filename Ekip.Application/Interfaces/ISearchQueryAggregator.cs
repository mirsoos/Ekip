using Ekip.Application.DTOs.Trend;

namespace Ekip.Application.Interfaces;

public interface ISearchQueryAggregator
{
    Task RecordSearchAsync(
        Guid cityId,
        string normalizedQuery,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetActiveCityIdsAsync(
        DateOnly utcDate,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PopularSearchQueryDto>> GetTopQueriesAsync(
        Guid cityId,
        DateOnly utcDate,
        int topCount,
        CancellationToken cancellationToken = default);

    Task ClearCityBufferAsync(
        Guid cityId,
        DateOnly utcDate,
        CancellationToken cancellationToken = default);
}