using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Trend;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Trend;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Trend.Queries.GetCityTrends;

internal sealed class GetCityTrendsQueryHandler(
    ITrendQueries trendQueries,
    ICacheService cacheService)
    : IQueryHandler<GetCityTrendsQuery, IReadOnlyList<CityTrendItemDto>>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(15);

    public async Task<Result<IReadOnlyList<CityTrendItemDto>>> Handle(
        GetCityTrendsQuery request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.CityTrends(request.CityId);
        var cachedAll = await cacheService.GetAsync<List<CityTrendItemDto>>(cacheKey, cancellationToken);

        if (cachedAll is null)
        {
            var freshAll = await trendQueries.GetLatestCityTrendsAsync(
                request.CityId,
                type: null,
                limit: 50,
                cancellationToken);

            await cacheService.SetAsync(cacheKey, freshAll, CacheTtl, cancellationToken);
            cachedAll = [.. freshAll];
        }

        IReadOnlyList<CityTrendItemDto> filtered = request.Type.HasValue
            ? cachedAll.Where(t => t.Type == request.Type.Value).Take(request.Limit).ToList()
            : cachedAll.Take(request.Limit).ToList();

        return Result.Success(filtered);
    }
}