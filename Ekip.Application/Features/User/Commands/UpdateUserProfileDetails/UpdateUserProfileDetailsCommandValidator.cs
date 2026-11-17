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

        RuleFor(x => x.FirstName)
            .NotEmpty()
            .WithError(UserErrors.InvalidFirstName)
            .MaximumLength(100)
            .WithError(UserErrors.InvalidFirstName);

        RuleFor(x => x.LastName)
            .NotEmpty()
            .WithError(UserErrors.InvalidLastName)
            .MaximumLength(100)
            .WithError(UserErrors.InvalidLastName);

        RuleFor(x => x.Bio)
            .MaximumLength(1000)
            .When(x => !string.IsNullOrWhiteSpace(x.Bio))
            .WithError(UserErrors.InvalidBio);

        RuleFor(x => x.JobTitle)
            .MaximumLength(150)
            .When(x => !string.IsNullOrWhiteSpace(x.JobTitle))
            .WithError(UserErrors.InvalidJobTitle);

        RuleFor(x => x.CityId)
            .Must(id => id is null || id != Guid.Empty)
            .WithError(UserErrors.InvalidCityId);
    }
}