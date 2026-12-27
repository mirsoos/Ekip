using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.ChangeUsername;

public sealed class ChangeUsernameCommandValidator : AbstractValidator<ChangeUsernameCommand>
{
    public ChangeUsernameCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.NewUsername)
            .NotEmpty()
            .WithError(UserErrors.InvalidUsername)
            .Length(3, 50)
            .WithError(UserErrors.InvalidUsername);
    }
}