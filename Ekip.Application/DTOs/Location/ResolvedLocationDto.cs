namespace Ekip.Application.DTOs.Location;
public sealed record ResolvedLocationDto(
    CountryDto Country,
    ProvinceDto Province,
    CityDto City,
    double DistanceMeters);