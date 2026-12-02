using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Extensions;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.ResetPasswordWithOtp;

public sealed class ResetPasswordWithOtpCommandValidator
    : AbstractValidator<ResetPasswordWithOtpCommand>
{
    public ResetPasswordWithOtpCommandValidator()
    {
        RuleFor(x => x.Channel)
            .IsInEnum()
            .WithError(AuthErrors.InvalidOtpChannel);

        RuleFor(x => x.Identifier)
            .NotEmpty()
            .MaximumLength(256)
            .WithError(AuthErrors.InvalidIdentifier);

        RuleFor(x => x.Code)
            .Must(code => code.IsNumericCode(4, 8))
            .WithError(AuthErrors.InvalidOtpCode);

        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .Length(8, 128)
            .WithError(UserErrors.InvalidPassword);
    }
}