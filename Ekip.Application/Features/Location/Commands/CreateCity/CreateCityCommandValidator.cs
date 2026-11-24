using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Location;
using FluentValidation;

namespace Ekip.Application.Features.Location.Commands.CreateCity;

public sealed class CreateCityCommandValidator : AbstractValidator<CreateCityCommand>
{
    public CreateCityCommandValidator()
    {
        RuleFor(x => x.CountryId)
            .NotEmpty()
            .WithError(LocationErrors.InvalidCountryId);

        RuleFor(x => x.ProvinceId)
            .NotEmpty()
            .WithError(LocationErrors.InvalidProvinceId);

        RuleFor(x => x.NativeName)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(LocationErrors.InvalidNativeName);

        RuleFor(x => x.EnglishName)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(LocationErrors.InvalidEnglishName);

        RuleFor(x => x.Latitude)
            .Must(lat => double.IsFinite(lat) && lat is >= -90.0 and <= 90.0)
            .WithError(LocationErrors.InvalidLatitude);

        RuleFor(x => x.Longitude)
            .Must(lng => double.IsFinite(lng) && lng is >= -180.0 and <= 180.0)
            .WithError(LocationErrors.InvalidLongitude);

        RuleFor(x => x.DefaultZoomLevel)
            .Must(z => double.IsFinite(z) && z is >= 1.0 and <= 22.0)
            .WithError(LocationErrors.InvalidZoomLevel);

        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0)
            .WithError(LocationErrors.InvalidDisplayOrder);
    }
}