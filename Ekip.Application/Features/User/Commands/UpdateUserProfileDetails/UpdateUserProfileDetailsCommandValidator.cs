using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.UpdateProfileDetails;

public sealed class UpdateProfileDetailsCommandValidator : AbstractValidator<UpdateProfileDetailsCommand>
{
    public UpdateProfileDetailsCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithError(UserErrors.ProfileNotFound);

        RuleFor(x => x.FirstName)
            .NotEmpty().WithError(UserErrors.InvalidFirstName)
            .Length(1, 100).WithError(UserErrors.InvalidFirstName);

        RuleFor(x => x.LastName)
            .NotEmpty().WithError(UserErrors.InvalidLastName)
            .Length(1, 100).WithError(UserErrors.InvalidLastName);

        RuleFor(x => x.Bio)
            .MaximumLength(1000).When(x => !string.IsNullOrWhiteSpace(x.Bio))
            .WithError(UserErrors.InvalidBio);

        RuleFor(x => x.JobTitle)
            .MaximumLength(150).When(x => !string.IsNullOrWhiteSpace(x.JobTitle))
            .WithError(UserErrors.InvalidJobTitle);
    }
}