using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Location;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Commands.CreateEkip;

public sealed class CreateEkipCommandValidator : AbstractValidator<CreateEkipCommand>
{
    public CreateEkipCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(EkipErrors.InvalidIdempotencyKey);

        RuleFor(x => x.CreatorId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidCreatorId);

        RuleFor(x => x.CityId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidCityId);

        RuleFor(x => x.Category)
            .IsInEnum()
            .WithError(EkipErrors.InvalidCategory);

        RuleFor(x => x.HostComposition)
            .IsInEnum()
            .WithError(EkipErrors.InvalidHostComposition);

        RuleFor(x => x.TargetGender)
            .IsInEnum()
            .WithError(EkipErrors.InvalidTargetGender);

        RuleFor(x => x.Title)
            .NotEmpty().WithError(EkipErrors.InvalidTitle)
            .Length(3, 100).WithError(EkipErrors.InvalidTitle);

        RuleFor(x => x.Description)
            .NotEmpty().WithError(EkipErrors.InvalidDescription)
            .Length(10, 2000).WithError(EkipErrors.InvalidDescription);

        RuleFor(x => x.SubCategory)
            .NotEmpty().WithError(EkipErrors.InvalidSubCategory)
            .Length(2, 50).WithError(EkipErrors.InvalidSubCategory);

        RuleFor(x => x.LocationName)
            .NotEmpty().WithError(EkipErrors.InvalidLocationName)
            .Length(2, 100).WithError(EkipErrors.InvalidLocationName);

        RuleFor(x => x.AddressDetail)
            .NotEmpty().WithError(EkipErrors.InvalidAddressDetail)
            .Length(5, 500).WithError(EkipErrors.InvalidAddressDetail);

        RuleFor(x => x.Latitude)
            .Must(lat => double.IsFinite(lat) && lat is >= -90.0 and <= 90.0)
            .WithError(LocationErrors.InvalidLatitude);

        RuleFor(x => x.Longitude)
            .Must(lon => double.IsFinite(lon) && lon is >= -180.0 and <= 180.0)
            .WithError(LocationErrors.InvalidLongitude);

        RuleFor(x => x.MinMembers)
            .GreaterThanOrEqualTo(2)
            .WithError(EkipErrors.InvalidMinMembers);

        RuleFor(x => x.MaxMembers)
            .GreaterThanOrEqualTo(x => x.MinMembers)
            .When(x => x.MaxMembers.HasValue)
            .WithError(EkipErrors.InvalidMaxMembers);

        RuleFor(x => x.DurationHours)
            .InclusiveBetween(0.5, 168.0)
            .WithError(EkipErrors.InvalidDurationHours);

        RuleFor(x => x.EstimatedCost)
            .GreaterThanOrEqualTo(0)
            .When(x => x.EstimatedCost.HasValue)
            .WithError(EkipErrors.InvalidEstimatedCost);

        RuleFor(x => x.AllowedJoinTypes)
            .NotEmpty()
            .WithError(EkipErrors.InvalidJoinTypes);

        RuleFor(x => x.RecurringEkipId)
            .Must(id => id is null || id != Guid.Empty)
            .WithError(EkipErrors.InvalidRecurringEkipId);

        RuleFor(x => x.SponsoredPlaceId)
            .Must(id => id is null || id != Guid.Empty)
            .WithError(EkipErrors.InvalidSponsoredPlaceId);

        RuleForEach(x => x.HostCompanionUserIds)
            .NotEmpty()
            .WithError(EkipErrors.InvalidCompanionId);

        RuleFor(x => x.MediaAssetIds)
            .Must(m => m is null || m.Count <= 5)
            .WithError(EkipErrors.TooManyMediaAssets);

        RuleForEach(x => x.MediaAssetIds)
            .NotEmpty()
            .WithError(EkipErrors.InvalidMediaAssetId);

        RuleFor(x => x.Tags)
            .Must(t => t is null || t.Count <= 10)
            .WithError(EkipErrors.TooManyTags);
    }
}