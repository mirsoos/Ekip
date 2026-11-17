using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.SetMoodWidget;

public sealed class SetMoodWidgetCommandValidator : AbstractValidator<SetMoodWidgetCommand>
{
    public SetMoodWidgetCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithError(UserErrors.ProfileNotFound);

        RuleFor(x => x.MoodDescription)
            .MaximumLength(100).When(x => !string.IsNullOrWhiteSpace(x.MoodDescription))
            .WithError(UserErrors.InvalidBio);
    }
}