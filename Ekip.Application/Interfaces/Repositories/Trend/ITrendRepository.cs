using Ekip.Domain.Entities.Trend;

namespace Ekip.Application.Interfaces.Repositories.Trend;

public interface ITrendRepository
{
    Task<bool> CityExistsAndActiveAsync(Guid cityId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetActiveCityIdsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TrendCandidateSource>> GetRecentEkipTrendSourcesAsync(
        Guid cityId,
        DateTime sinceUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, long>> GetSearchCountsSinceAsync(
        Guid cityId,
        DateTime sinceUtc,
        CancellationToken cancellationToken = default);

    void AddSearchQueryLogs(IEnumerable<SearchQueryLog> logs);

    void AddSnapshots(IEnumerable<CityTrendSnapshot> snapshots);
}

public sealed record TrendCandidateSource(
    string SubCategory,
    string LocationName,
    IReadOnlyList<string> Tags,
    int ViewsCount);