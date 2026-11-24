using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Location;
using FluentValidation;

namespace Ekip.Application.Features.Location.Queries.FindNearestCity;

public sealed class FindNearestCityQueryValidator : AbstractValidator<FindNearestCityQuery>
{
    public FindNearestCityQueryValidator()
    {
        RuleFor(x => x.Latitude)
            .Must(lat => double.IsFinite(lat) && lat is >= -90.0 and <= 90.0)
            .WithError(LocationErrors.InvalidLatitude);

        RuleFor(x => x.Longitude)
            .Must(lng => double.IsFinite(lng) && lng is >= -180.0 and <= 180.0)
            .WithError(LocationErrors.InvalidLongitude);

        RuleFor(x => x.MaxDistanceKm)
            .Must(d => double.IsFinite(d) && d is >= 1.0 and <= 500.0)
            .WithError(LocationErrors.InvalidMaxDistance);
    }
}