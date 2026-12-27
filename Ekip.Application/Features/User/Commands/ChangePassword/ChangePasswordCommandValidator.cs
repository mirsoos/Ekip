using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.ChangePassword;

public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.CurrentSessionId)
            .NotEmpty()
            .WithError(AuthErrors.SessionNotFound);

        RuleFor(x => x.CurrentPassword)
            .NotEmpty()
            .WithError(UserErrors.InvalidCurrentPassword);

        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .WithError(UserErrors.InvalidPassword)
            .Length(8, 128)
            .WithError(UserErrors.InvalidPassword);
    }
}