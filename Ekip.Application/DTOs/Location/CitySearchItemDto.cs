namespace Ekip.Application.DTOs.Location;
public sealed record CitySearchItemDto(
    Guid Id,
    Guid CountryId,
    Guid ProvinceId,
    string ProvinceNativeName,
    string ProvinceEnglishName,
    string NativeName,
    string EnglishName,
    double Latitude,
    double Longitude,
    double DefaultZoomLevel,
    int DisplayOrder);