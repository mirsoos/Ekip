using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Location;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Location.Queries.GetProvincesByCountry;

internal sealed class GetProvincesByCountryQueryHandler(
    ILocationQueries locationQueries,
    ICacheService cacheService)
    : IQueryHandler<GetProvincesByCountryQuery, IReadOnlyList<ProvinceDto>>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(6);

    public async Task<Result<IReadOnlyList<ProvinceDto>>> Handle(
        GetProvincesByCountryQuery request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.ActiveProvincesByCountry(request.CountryId);
        var cached = await cacheService.GetAsync<List<ProvinceDto>>(cacheKey, cancellationToken);
        if (cached is not null)
            return Result.Success<IReadOnlyList<ProvinceDto>>(cached);

        var provinces = await locationQueries.GetActiveProvincesByCountryAsync(
            request.CountryId,
            cancellationToken);

        await cacheService.SetAsync(cacheKey, provinces, CacheTtl, cancellationToken);
        return Result.Success(provinces);
    }
}