using Ekip.Application.DTOs.Ekip;
using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Location;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Queries.GetEkipFeed;

public sealed class GetEkipFeedQueryValidator : AbstractValidator<GetEkipFeedQuery>
{
    public GetEkipFeedQueryValidator()
    {
        RuleFor(x => x.CityId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidCityId);

        RuleFor(x => x.Category)
            .IsInEnum()
            .When(x => x.Category.HasValue)
            .WithError(EkipErrors.InvalidCategory);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(EkipErrors.InvalidPageSize);

        RuleFor(x => x)
            .Must(x =>
            {
                var count = (x.ViewerLatitude.HasValue ? 1 : 0)
                          + (x.ViewerLongitude.HasValue ? 1 : 0)
                          + (x.RadiusMeters.HasValue ? 1 : 0);
                return count is 0 or 3;
            })
            .WithError(EkipErrors.InvalidSpatialQuery);

        RuleFor(x => x.ViewerLatitude)
            .Must(lat => double.IsFinite(lat!.Value) && lat.Value is >= -90.0 and <= 90.0)
            .When(x => x.ViewerLatitude.HasValue)
            .WithError(LocationErrors.InvalidLatitude);

        RuleFor(x => x.ViewerLongitude)
            .Must(lon => double.IsFinite(lon!.Value) && lon.Value is >= -180.0 and <= 180.0)
            .When(x => x.ViewerLongitude.HasValue)
            .WithError(LocationErrors.InvalidLongitude);

        RuleFor(x => x.RadiusMeters)
            .Must(r => double.IsFinite(r!.Value) && r.Value is >= 100.0 and <= 100_000.0)
            .When(x => x.RadiusMeters.HasValue)
            .WithError(EkipErrors.InvalidSearchRadius);

        RuleFor(x => x)
            .Must(IsValidCursor)
            .When(x => !string.IsNullOrWhiteSpace(x.Cursor))
            .WithError(EkipErrors.InvalidCursor);
    }

    private static bool IsValidCursor(GetEkipFeedQuery query)
    {
        var isSpatial = query.ViewerLatitude.HasValue
                     && query.ViewerLongitude.HasValue
                     && query.RadiusMeters.HasValue;

        if (isSpatial)
        {
            return CursorCodec.TryDecodeComposite<EkipSpatialFeedCursor>(query.Cursor, out var spatialCursor)
                && spatialCursor.HasValue
                && spatialCursor.Value.Id != Guid.Empty
                && double.IsFinite(spatialCursor.Value.DistanceMeters)
                && spatialCursor.Value.DistanceMeters >= 0.0;
        }

        return CursorCodec.TryDecodeComposite<EkipCityFeedCursor>(query.Cursor, out var cityCursor)
            && cityCursor.HasValue
            && cityCursor.Value.Id != Guid.Empty
            && cityCursor.Value.EventDateTimeUtc != default;
    }
}