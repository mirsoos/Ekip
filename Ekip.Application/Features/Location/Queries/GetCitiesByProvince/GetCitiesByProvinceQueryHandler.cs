using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Location;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Location.Queries.GetCitiesByProvince;

internal sealed class GetCitiesByProvinceQueryHandler(
    ILocationQueries locationQueries,
    ICacheService cacheService)
    : IQueryHandler<GetCitiesByProvinceQuery, IReadOnlyList<CityDto>>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(6);

    public async Task<Result<IReadOnlyList<CityDto>>> Handle(
        GetCitiesByProvinceQuery request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.ActiveCitiesByProvince(request.ProvinceId);
        var cached = await cacheService.GetAsync<List<CityDto>>(cacheKey, cancellationToken);
        if (cached is not null)
            return Result.Success<IReadOnlyList<CityDto>>(cached);

        var cities = await locationQueries.GetActiveCitiesByProvinceAsync(
            request.ProvinceId,
            cancellationToken);

        await cacheService.SetAsync(cacheKey, cities, CacheTtl, cancellationToken);
        return Result.Success(cities);
    }
}