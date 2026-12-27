using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Location.Commands.UpdateCountry;

public sealed record UpdateCountryCommand(
    Guid CountryId,
    PatchField<string> NativeName,
    PatchField<string> EnglishName,
    PatchField<string> IsoCode,
    PatchField<string> PhonePrefix,
    PatchField<string> CurrencyCode,
    PatchField<string> DefaultTimeZoneId,
    PatchField<int> DisplayOrder,
    PatchField<bool> IsActive) : ICommand;