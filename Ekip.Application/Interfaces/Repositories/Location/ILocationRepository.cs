using Ekip.Domain.Entities.Location;

namespace Ekip.Application.Interfaces.Repositories.Location;

public interface ILocationRepository
{
    Task<Country?> GetCountryByIdAsync(Guid countryId, CancellationToken cancellationToken = default);

    Task<bool> CountryExistsAsync(Guid countryId, CancellationToken cancellationToken = default);

    Task<bool> IsCountryIsoCodeTakenAsync(
        string isoCode,
        Guid? excludeCountryId = null,
        CancellationToken cancellationToken = default);

    Task<bool> IsCountryNameTakenAsync(
        string englishName,
        string nativeName,
        Guid? excludeCountryId = null,
        CancellationToken cancellationToken = default);

    void AddCountry(Country country);

    Task<Province?> GetProvinceByIdAsync(Guid provinceId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetProvinceIdsByCountryAsync(
        Guid countryId,
        CancellationToken cancellationToken = default);

    Task<bool> IsProvinceNameTakenAsync(
        Guid countryId,
        string englishName,
        string nativeName,
        Guid? excludeProvinceId = null,
        CancellationToken cancellationToken = default);

    void AddProvince(Province province);

    Task<City?> GetCityByIdAsync(Guid cityId, CancellationToken cancellationToken = default);

    Task<bool> IsCityNameTakenAsync(
        Guid provinceId,
        string englishName,
        string nativeName,
        Guid? excludeCityId = null,
        CancellationToken cancellationToken = default);

    void AddCity(City city);
}