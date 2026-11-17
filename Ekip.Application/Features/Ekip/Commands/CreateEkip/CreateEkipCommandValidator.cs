using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Ekip;
using FluentValidation;

namespace Ekip.Application.Features.Ekip.Commands.CreateEkip;

public sealed class CreateEkipCommandValidator : AbstractValidator<CreateEkipCommand>
{
    public CreateEkipCommandValidator()
    {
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

        RuleFor(x => x.MinMembers)
            .GreaterThanOrEqualTo(2).WithError(EkipErrors.InvalidMinMembers);

        RuleFor(x => x.MaxMembers)
            .GreaterThanOrEqualTo(x => x.MinMembers).When(x => x.MaxMembers.HasValue).WithError(EkipErrors.InvalidMaxMembers);

        RuleFor(x => x.DurationHours)
            .InclusiveBetween(0.5, 168.0).WithError(EkipErrors.InvalidDurationHours);

        RuleFor(x => x.EstimatedCost)
            .GreaterThanOrEqualTo(0).When(x => x.EstimatedCost.HasValue).WithError(EkipErrors.InvalidEstimatedCost);

        RuleFor(x => x.AllowedJoinTypes)
            .NotEmpty().WithError(EkipErrors.InvalidJoinTypes);
    }
}