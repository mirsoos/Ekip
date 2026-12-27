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

        RuleFor(x => x.NativeName.Value)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(LocationErrors.InvalidNativeName)
            .When(x => x.NativeName.IsSpecified);

        RuleFor(x => x.EnglishName.Value)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(LocationErrors.InvalidEnglishName)
            .When(x => x.EnglishName.IsSpecified);

        RuleFor(x => x.IsoCode.Value)
            .Must(v => v.TryNormalizeIsoCountryCode(out _))
            .WithError(LocationErrors.InvalidIsoCode)
            .When(x => x.IsoCode.IsSpecified);

        RuleFor(x => x.PhonePrefix.Value)
            .Must(v => v.TryNormalizePhonePrefix(out _))
            .WithError(LocationErrors.InvalidPhonePrefix)
            .When(x => x.PhonePrefix.IsSpecified);

        RuleFor(x => x.CurrencyCode.Value)
            .Must(v => v.TryNormalizeCurrencyCode(out _))
            .WithError(LocationErrors.InvalidCurrencyCode)
            .When(x => x.CurrencyCode.IsSpecified);

        RuleFor(x => x.DefaultTimeZoneId.Value)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(LocationErrors.InvalidTimeZoneId)
            .When(x => x.DefaultTimeZoneId.IsSpecified);

        RuleFor(x => x.DisplayOrder.Value)
            .GreaterThanOrEqualTo(0)
            .WithError(LocationErrors.InvalidDisplayOrder)
            .When(x => x.DisplayOrder.IsSpecified);
    }
}