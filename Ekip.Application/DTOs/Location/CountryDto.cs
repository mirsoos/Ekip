namespace Ekip.Application.DTOs.Location;
public sealed record CountryDto(
    Guid Id,
    string NativeName,
    string EnglishName,
    string IsoCode,
    string PhonePrefix,
    string CurrencyCode,
    string DefaultTimeZoneId,
    int DisplayOrder);
