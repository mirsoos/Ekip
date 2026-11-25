using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Trend;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Trend;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Trend.Queries.GetPopularSearchQueries;

internal sealed class GetPopularSearchQueriesQueryHandler(
    ITrendQueries trendQueries,
    ISearchQueryAggregator searchAggregator,
    ICacheService cacheService,
    TimeProvider timeProvider)
    : IQueryHandler<GetPopularSearchQueriesQuery, IReadOnlyList<PopularSearchQueryDto>>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(15);

    public async Task<Result<IReadOnlyList<PopularSearchQueryDto>>> Handle(
        GetPopularSearchQueriesQuery request,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(utcNow);

        // Merge live Redis buffer + persisted SearchQueryLog (with short cache for DB slice)
        var dbCacheKey = RedisSchemaKey.CityPopularSearches(request.CityId);
        var dbPopular = await cacheService.GetAsync<List<PopularSearchQueryDto>>(dbCacheKey, cancellationToken);

        if (dbPopular is null)
        {
            var freshDb = await trendQueries.GetPopularSearchQueriesAsync(
                request.CityId,
                utcNow.AddHours(-24),
                limit: 50,
                cancellationToken);

            await cacheService.SetAsync(dbCacheKey, freshDb, CacheTtl, cancellationToken);
            dbPopular = [.. freshDb];
        }

        var liveBuffered = await searchAggregator.GetTopQueriesAsync(
            request.CityId,
            today,
            topCount: 50,
            cancellationToken);

        var merged = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in dbPopular)
            merged[item.Query] = item.SearchCount;

        foreach (var item in liveBuffered)
            merged[item.Query] = merged.GetValueOrDefault(item.Query) + item.SearchCount;

        IReadOnlyList<PopularSearchQueryDto> result = merged
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Take(request.Limit)
            .Select(kv => new PopularSearchQueryDto(kv.Key, kv.Value))
            .ToList();

        return Result.Success(result);
    }
}