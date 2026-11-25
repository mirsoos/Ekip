using Ekip.Application.Interfaces.Repositories.Trend;
using Ekip.Domain.Entities.Trend;
using Ekip.Domain.Enums.Ekip;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Trend;

internal sealed class TrendRepository(EkipDbContext dbContext) : ITrendRepository
{
    public Task<bool> CityExistsAndActiveAsync(
        Guid cityId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Cities
            .AsNoTracking()
            .AnyAsync(c => c.Id == cityId && c.IsActive, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetActiveCityIdsAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Cities
            .AsNoTracking()
            .Where(c => c.IsActive)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TrendCandidateSource>> GetRecentEkipTrendSourcesAsync(
        Guid cityId,
        DateTime sinceUtc,
        CancellationToken cancellationToken = default)
    {
        var rows = await dbContext.Ekips
            .AsNoTracking()
            .Where(e => e.CityId == cityId &&
                        e.ModerationStatus == EkipModerationStatus.Approved &&
                        (e.LifecycleStatus == EkipLifecycleStatus.Published ||
                         e.LifecycleStatus == EkipLifecycleStatus.Full) &&
                        e.CreatedAtUtc >= sinceUtc)
            .Select(e => new
            {
                e.SubCategory,
                e.LocationName,
                e.Tags,
                e.ViewsCount
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new TrendCandidateSource(r.SubCategory, r.LocationName, r.Tags.ToList(), r.ViewsCount))
            .ToList();
    }

    public async Task<IReadOnlyDictionary<string, long>> GetSearchCountsSinceAsync(
        Guid cityId,
        DateTime sinceUtc,
        CancellationToken cancellationToken = default)
    {
        var rows = await dbContext.SearchQueryLogs
                    .AsNoTracking()
                    .Where(s => s.CityId == cityId && s.CreatedAtUtc >= sinceUtc && s.ResultsCount > 0)
                    .GroupBy(s => s.NormalizedQuery)
                    .Select(g => new { Query = g.Key, Count = g.Sum(x => (long)x.ResultsCount) })
                    .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.Query, r => r.Count, StringComparer.OrdinalIgnoreCase);
    }

    public void AddSearchQueryLogs(IEnumerable<SearchQueryLog> logs)
    {
        dbContext.SearchQueryLogs.AddRange(logs);
    }

    public void AddSnapshots(IEnumerable<CityTrendSnapshot> snapshots)
    {
        dbContext.CityTrendSnapshots.AddRange(snapshots);
    }
}