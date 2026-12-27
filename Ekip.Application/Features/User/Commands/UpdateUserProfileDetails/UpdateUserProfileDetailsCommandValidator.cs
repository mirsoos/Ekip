using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.UpdateProfileDetails;

public sealed class UpdateUserProfileDetailsCommandValidator : AbstractValidator<UpdateProfileDetailsCommand>
{
    public UpdateUserProfileDetailsCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.FirstName.Value)
            .NotEmpty()
            .WithError(UserErrors.InvalidFirstName)
            .MaximumLength(100)
            .WithError(UserErrors.InvalidFirstName)
            .When(x => x.FirstName.IsSpecified);

        RuleFor(x => x.LastName.Value)
            .NotEmpty()
            .WithError(UserErrors.InvalidLastName)
            .MaximumLength(100)
            .WithError(UserErrors.InvalidLastName)
            .When(x => x.LastName.IsSpecified);

        RuleFor(x => x.Bio.Value)
            .MaximumLength(1000)
            .WithError(UserErrors.InvalidBio)
            .When(x => x.Bio.IsSpecified);

        RuleFor(x => x.JobTitle.Value)
            .MaximumLength(150)
            .WithError(UserErrors.InvalidJobTitle)
            .When(x => x.JobTitle.IsSpecified);

        RuleFor(x => x.CityId.Value)
            .Must(id => id is null || id != Guid.Empty)
            .WithError(UserErrors.InvalidCityId)
            .When(x => x.CityId.IsSpecified);
    }
}