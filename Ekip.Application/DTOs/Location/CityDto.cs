namespace Ekip.Application.DTOs.Location;
public sealed record CityDto(
    Guid Id,
    Guid CountryId,
    Guid ProvinceId,
    string NativeName,
    string EnglishName,
    double Latitude,
    double Longitude,
    double DefaultZoomLevel,
    int DisplayOrder);