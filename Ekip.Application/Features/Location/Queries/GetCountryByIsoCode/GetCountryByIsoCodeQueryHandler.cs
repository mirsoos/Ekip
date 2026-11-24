using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Location;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Location.Queries.GetCountryByIsoCode;

internal sealed class GetCountryByIsoCodeQueryHandler(
    ILocationQueries locationQueries,
    ICacheService cacheService) : IQueryHandler<GetCountryByIsoCodeQuery, CountryDto>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(6);

    public async Task<Result<CountryDto>> Handle(
        GetCountryByIsoCodeQuery request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.CountryByIsoCode(request.IsoCode);
        var cached = await cacheService.GetAsync<CountryDto>(cacheKey, cancellationToken);
        if (cached is not null)
            return cached;

        var country = await locationQueries.GetActiveCountryByIsoCodeAsync(request.IsoCode, cancellationToken);
        if (country is null)
            return LocationErrors.CountryNotFound;

        await cacheService.SetAsync(cacheKey, country, CacheTtl, cancellationToken);
        return country;
    }
}