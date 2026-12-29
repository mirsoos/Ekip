using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.CompleteOnboardingTour;

public sealed class CompleteOnboardingTourCommandValidator : AbstractValidator<CompleteOnboardingTourCommand>
{
    public CompleteOnboardingTourCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}