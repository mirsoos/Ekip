using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Location.Commands.UpdateCountry;

public sealed record UpdateCountryCommand(
    Guid CountryId,
    string NativeName,
    string EnglishName,
    string IsoCode,
    string PhonePrefix,
    string CurrencyCode,
    string DefaultTimeZoneId,
    int DisplayOrder,
    bool IsActive) : ICommand;