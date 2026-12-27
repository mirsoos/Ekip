using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Location;
using FluentValidation;

namespace Ekip.Application.Features.Location.Commands.UpdateCity;

public sealed class UpdateCityCommandValidator : AbstractValidator<UpdateCityCommand>
{
    public UpdateCityCommandValidator()
    {
        RuleFor(x => x.CityId)
            .NotEmpty()
            .WithError(LocationErrors.InvalidCityId);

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

        RuleFor(x => x.Latitude.Value)
            .Must(lat => double.IsFinite(lat) && lat is >= -90.0 and <= 90.0)
            .WithError(LocationErrors.InvalidLatitude)
            .When(x => x.Latitude.IsSpecified);

        RuleFor(x => x.Longitude.Value)
            .Must(lng => double.IsFinite(lng) && lng is >= -180.0 and <= 180.0)
            .WithError(LocationErrors.InvalidLongitude)
            .When(x => x.Longitude.IsSpecified);

        RuleFor(x => x.DefaultZoomLevel.Value)
            .Must(z => double.IsFinite(z) && z is >= 1.0 and <= 22.0)
            .WithError(LocationErrors.InvalidZoomLevel)
            .When(x => x.DefaultZoomLevel.IsSpecified);

        RuleFor(x => x.DisplayOrder.Value)
            .GreaterThanOrEqualTo(0)
            .WithError(LocationErrors.InvalidDisplayOrder)
            .When(x => x.DisplayOrder.IsSpecified);
    }
}