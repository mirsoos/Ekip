using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Location;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Location.Queries.GetActiveCountries;

internal sealed class GetActiveCountriesQueryHandler(
    ILocationQueries locationQueries,
    ICacheService cacheService)
    : IQueryHandler<GetActiveCountriesQuery, IReadOnlyList<CountryDto>>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(6);

    public async Task<Result<IReadOnlyList<CountryDto>>> Handle(
        GetActiveCountriesQuery request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.ActiveCountries();
        var cached = await cacheService.GetAsync<List<CountryDto>>(cacheKey, cancellationToken);
        if (cached is not null)
            return Result.Success<IReadOnlyList<CountryDto>>(cached);

        var countries = await locationQueries.GetActiveCountriesAsync(cancellationToken);
        await cacheService.SetAsync(cacheKey, countries, CacheTtl, cancellationToken);

        return Result.Success(countries);
    }
}