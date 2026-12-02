using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Extensions;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.SetTwoFactorWithOtp;

public sealed class SetTwoFactorWithOtpCommandValidator : AbstractValidator<SetTwoFactorWithOtpCommand>
{
    public SetTwoFactorWithOtpCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Code)
            .Must(code => code.IsNumericCode(4, 8))
            .WithError(AuthErrors.InvalidOtpCode);
    }
}