using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Location;
using FluentValidation;

namespace Ekip.Application.Features.Location.Commands.UpdateProvince;

public sealed class UpdateProvinceCommandValidator : AbstractValidator<UpdateProvinceCommand>
{
    public UpdateProvinceCommandValidator()
    {
        RuleFor(x => x.ProvinceId)
            .NotEmpty()
            .WithError(LocationErrors.InvalidProvinceId);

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

        RuleFor(x => x.DisplayOrder.Value)
            .GreaterThanOrEqualTo(0)
            .WithError(LocationErrors.InvalidDisplayOrder)
            .When(x => x.DisplayOrder.IsSpecified);
    }
}