using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Location.Commands.CreateCountry;

public sealed record CreateCountryCommand(
    string NativeName,
    string EnglishName,
    string IsoCode,
    string PhonePrefix,
    string CurrencyCode,
    string DefaultTimeZoneId,
    int DisplayOrder = 0,
    bool IsActive = true) : ICommand<Guid>;