using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Location;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Commands.CheckInEkipMember;

public sealed class CheckInEkipMemberCommandValidator : AbstractValidator<CheckInEkipMemberCommand>
{
    public CheckInEkipMemberCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(EkipErrors.InvalidIdempotencyKey);

        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidEkipId);

        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(EkipErrors.InvalidUserId);

        RuleFor(x => x.Latitude)
            .Must(lat => double.IsFinite(lat) && lat is >= -90.0 and <= 90.0)
            .WithError(LocationErrors.InvalidLatitude);

        RuleFor(x => x.Longitude)
            .Must(lon => double.IsFinite(lon) && lon is >= -180.0 and <= 180.0)
            .WithError(LocationErrors.InvalidLongitude);
    }
}