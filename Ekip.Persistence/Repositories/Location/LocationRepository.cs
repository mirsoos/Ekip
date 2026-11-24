using Ekip.Application.Interfaces.Repositories.Location;
using Ekip.Domain.Entities.Location;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Location;

internal sealed class LocationRepository(EkipDbContext dbContext) : ILocationRepository
{
    public Task<Country?> GetCountryByIdAsync(
        Guid countryId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Countries
            .FirstOrDefaultAsync(c => c.Id == countryId, cancellationToken);
    }

    public Task<bool> CountryExistsAsync(
        Guid countryId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Countries
            .AnyAsync(c => c.Id == countryId, cancellationToken);
    }

    public Task<bool> IsCountryIsoCodeTakenAsync(
        string isoCode,
        Guid? excludeCountryId = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedIso = isoCode.Trim().ToUpperInvariant();

        var query = dbContext.Countries.Where(c => c.IsoCode == normalizedIso);
        if (excludeCountryId.HasValue)
            query = query.Where(c => c.Id != excludeCountryId.Value);

        return query.AnyAsync(cancellationToken);
    }

    public Task<bool> IsCountryNameTakenAsync(
        string englishName,
        string nativeName,
        Guid? excludeCountryId = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedEnglish = englishName.Trim().ToLower();
        var normalizedNative = nativeName.Trim().ToLower();

        var query = dbContext.Countries.Where(c =>
            c.EnglishName.ToLower() == normalizedEnglish ||
            c.NativeName.ToLower() == normalizedNative);

        if (excludeCountryId.HasValue)
            query = query.Where(c => c.Id != excludeCountryId.Value);

        return query.AnyAsync(cancellationToken);
    }

    public void AddCountry(Country country)
    {
        dbContext.Countries.Add(country);
    }

    public Task<Province?> GetProvinceByIdAsync(
        Guid provinceId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Provinces
            .FirstOrDefaultAsync(p => p.Id == provinceId, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetProvinceIdsByCountryAsync(
        Guid countryId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Provinces
            .Where(p => p.CountryId == countryId)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> IsProvinceNameTakenAsync(
        Guid countryId,
        string englishName,
        string nativeName,
        Guid? excludeProvinceId = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedEnglish = englishName.Trim().ToLower();
        var normalizedNative = nativeName.Trim().ToLower();

        var query = dbContext.Provinces.Where(p =>
            p.CountryId == countryId &&
            (p.EnglishName.ToLower() == normalizedEnglish ||
             p.NativeName.ToLower() == normalizedNative));

        if (excludeProvinceId.HasValue)
            query = query.Where(p => p.Id != excludeProvinceId.Value);

        return query.AnyAsync(cancellationToken);
    }

    public void AddProvince(Province province)
    {
        dbContext.Provinces.Add(province);
    }

    public Task<City?> GetCityByIdAsync(
        Guid cityId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Cities
            .FirstOrDefaultAsync(c => c.Id == cityId, cancellationToken);
    }

    public Task<bool> IsCityNameTakenAsync(
        Guid provinceId,
        string englishName,
        string nativeName,
        Guid? excludeCityId = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedEnglish = englishName.Trim().ToLower();
        var normalizedNative = nativeName.Trim().ToLower();

        var query = dbContext.Cities.Where(c =>
            c.ProvinceId == provinceId &&
            (c.EnglishName.ToLower() == normalizedEnglish ||
             c.NativeName.ToLower() == normalizedNative));

        if (excludeCityId.HasValue)
            query = query.Where(c => c.Id != excludeCityId.Value);

        return query.AnyAsync(cancellationToken);
    }

    public void AddCity(City city)
    {
        dbContext.Cities.Add(city);
    }
}