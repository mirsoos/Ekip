using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Trend;
using Ekip.Domain.Entities.Trend;
using Ekip.Domain.Enums.Trend;

namespace Ekip.Application.Services.Trend;

internal sealed class CityTrendCalculationProcessor(
    ITrendRepository trendRepository,
    ISearchQueryAggregator searchAggregator,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICityTrendCalculationProcessor
{
    private const int MaxTrendsPerCity = 30;
    private const int FlushTopQueriesLimit = 100;

    public async Task<int> RecalculateCityTrendsAsync(
        Guid cityId,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(utcNow);

        await FlushBufferedQueriesForCityAsync(cityId, today, utcNow, cancellationToken);

        var sinceUtc = utcNow.AddHours(-24);
        var sources = await trendRepository.GetRecentEkipTrendSourcesAsync(cityId, sinceUtc, cancellationToken);
        var dbSearchCounts = await trendRepository.GetSearchCountsSinceAsync(cityId, sinceUtc, cancellationToken);

        if (sources.Count == 0 && dbSearchCounts.Count == 0)
            return 0;

        var candidates = new Dictionary<(TrendType Type, string Keyword), (decimal Score, int EkipsCount)>();

        void AddCandidate(TrendType type, string rawKeyword, decimal weight)
        {
            if (string.IsNullOrWhiteSpace(rawKeyword))
                return;

            var keyword = rawKeyword.Trim();
            if (keyword.Length > 150)
                keyword = keyword[..150];

            var key = (type, keyword);
            candidates.TryGetValue(key, out var existing);
            candidates[key] = (existing.Score + weight, existing.EkipsCount + 1);
        }

        foreach (var src in sources)
        {
            var viewBoost = Math.Min(src.ViewsCount, 500) * 0.05m;
            var baseWeight = 1.0m + viewBoost;

            AddCandidate(TrendType.SubCategory, src.SubCategory, baseWeight);
            AddCandidate(TrendType.LocationName, src.LocationName, baseWeight * 0.9m);

            foreach (var tag in src.Tags)
                AddCandidate(TrendType.TagOrTopic, tag, baseWeight * 1.1m);
        }

        foreach (var (query, count) in dbSearchCounts)
        {
            var matched = false;
            var searchBoost = count * 0.5m;

            foreach (var key in candidates.Keys.Where(k =>
                         string.Equals(k.Keyword, query, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                var current = candidates[key];
                candidates[key] = (current.Score + searchBoost, current.EkipsCount);
                matched = true;
            }

            if (!matched)
            {
                var trimmed = query.Trim();
                if (trimmed.Length <= 150)
                {
                    candidates[(TrendType.TagOrTopic, trimmed)] = (searchBoost, 0);
                }
            }
        }

        var ranked = candidates
            .OrderByDescending(kv => kv.Value.Score)
            .ThenByDescending(kv => kv.Value.EkipsCount)
            .ThenBy(kv => kv.Key.Keyword, StringComparer.OrdinalIgnoreCase)
            .Take(MaxTrendsPerCity)
            .ToList();

        if (ranked.Count == 0)
            return 0;

        var snapshots = new List<CityTrendSnapshot>(ranked.Count);
        for (var i = 0; i < ranked.Count; i++)
        {
            var item = ranked[i];
            var snapshotResult = CityTrendSnapshot.Create(
                cityId: cityId,
                type: item.Key.Type,
                keyword: item.Key.Keyword,
                trendScore: item.Value.Score,
                activeEkipsCount: item.Value.EkipsCount,
                rank: i + 1,
                utcNow: utcNow);

            if (snapshotResult.IsSuccess)
                snapshots.Add(snapshotResult.Value);
        }

        if (snapshots.Count == 0)
            return 0;

        trendRepository.AddSnapshots(snapshots);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheService.RemoveAsync(RedisSchemaKey.CityTrends(cityId), cancellationToken);
        await cacheService.RemoveAsync(RedisSchemaKey.CityPopularSearches(cityId), cancellationToken);

        return snapshots.Count;
    }

    public async Task<int> FlushSearchBufferAndRecalculateAllAsync(
        CancellationToken cancellationToken = default)
    {
        var activeCityIds = await trendRepository.GetActiveCityIdsAsync(cancellationToken);
        var totalSnapshots = 0;

        foreach (var cityId in activeCityIds)
        {
            totalSnapshots += await RecalculateCityTrendsAsync(cityId, cancellationToken);
        }

        return totalSnapshots;
    }

    private async Task FlushBufferedQueriesForCityAsync(
        Guid cityId,
        DateOnly utcDate,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var topBuffered = await searchAggregator.GetTopQueriesAsync(
            cityId,
            utcDate,
            FlushTopQueriesLimit,
            cancellationToken);

        if (topBuffered.Count == 0)
            return;

        var logs = new List<SearchQueryLog>(topBuffered.Count);
        foreach (var entry in topBuffered)
        {
            var logResult = SearchQueryLog.Create(
                cityId: cityId,
                query: entry.Query,
                resultsCount: (int)Math.Min(entry.SearchCount, int.MaxValue),
                utcNow: utcNow);

            if (logResult.IsSuccess)
                logs.Add(logResult.Value);
        }

        if (logs.Count > 0)
        {
            trendRepository.AddSearchQueryLogs(logs);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await searchAggregator.ClearCityBufferAsync(cityId, utcDate, cancellationToken);
    }
}