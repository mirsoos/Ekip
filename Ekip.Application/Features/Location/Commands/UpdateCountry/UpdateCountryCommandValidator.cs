using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Extensions;
using FluentValidation;

namespace Ekip.Application.Features.Location.Commands.UpdateCountry;

public sealed class UpdateCountryCommandValidator : AbstractValidator<UpdateCountryCommand>
{
    public UpdateCountryCommandValidator()
    {
        RuleFor(x => x.CountryId)
            .NotEmpty()
            .WithError(LocationErrors.InvalidCountryId);

        RuleFor(x => x.NativeName)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(LocationErrors.InvalidNativeName);

        RuleFor(x => x.EnglishName)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(LocationErrors.InvalidEnglishName);

        RuleFor(x => x.IsoCode)
            .Must(v => v.TryNormalizeIsoCountryCode(out _))
            .WithError(LocationErrors.InvalidIsoCode);

        RuleFor(x => x.PhonePrefix)
            .Must(v => v.TryNormalizePhonePrefix(out _))
            .WithError(LocationErrors.InvalidPhonePrefix);

        RuleFor(x => x.CurrencyCode)
            .Must(v => v.TryNormalizeCurrencyCode(out _))
            .WithError(LocationErrors.InvalidCurrencyCode);

        RuleFor(x => x.DefaultTimeZoneId)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(LocationErrors.InvalidTimeZoneId);

        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0)
            .WithError(LocationErrors.InvalidDisplayOrder);
    }
}