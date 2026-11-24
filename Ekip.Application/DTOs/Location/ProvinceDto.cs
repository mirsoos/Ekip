namespace Ekip.Application.DTOs.Location;
public sealed record ProvinceDto(
    Guid Id,
    Guid CountryId,
    string NativeName,
    string EnglishName,
    int DisplayOrder);