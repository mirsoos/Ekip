using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Location;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Commands.CheckInEkipMember;

public sealed class CheckInEkipMemberCommandValidator : AbstractValidator<CheckInEkipMemberCommand>
{
    public CheckInEkipMemberCommandValidator()
    {
        RuleFor(x => x.Latitude)
            .InclusiveBetween(-90.0, 90.0).WithError(LocationErrors.InvalidLatitude);

        RuleFor(x => x.Longitude)
            .InclusiveBetween(-180.0, 180.0).WithError(LocationErrors.InvalidLongitude);
    }
}