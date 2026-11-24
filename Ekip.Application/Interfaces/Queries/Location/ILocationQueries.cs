using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;

namespace Ekip.Application.Interfaces.Queries.Location;

public interface ILocationQueries
{
    Task<IReadOnlyList<CountryDto>> GetActiveCountriesAsync(
        CancellationToken cancellationToken = default);

    Task<CountryDto?> GetActiveCountryByIsoCodeAsync(
        string isoCode,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProvinceDto>> GetActiveProvincesByCountryAsync(
        Guid countryId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CityDto>> GetActiveCitiesByProvinceAsync(
        Guid provinceId,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<CitySearchItemDto>> SearchActiveCitiesInCountryAsync(
        Guid countryId,
        string? searchTerm,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ResolvedLocationDto?> FindNearestActiveCityAsync(
        double latitude,
        double longitude,
        double maxDistanceKm,
        CancellationToken cancellationToken = default);
}