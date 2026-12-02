using Ekip.Application.Extensions;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.RequestOtp;

public sealed class RequestOtpCommandValidator : AbstractValidator<RequestOtpCommand>
{
    public RequestOtpCommandValidator()
    {
        RuleFor(x => x.Purpose)
            .IsInEnum()
            .Must(p => p is OtpPurpose.RegisterVerification or OtpPurpose.Login or OtpPurpose.ResetPassword)
            .WithError(AuthErrors.InvalidOtpPurpose);

        RuleFor(x => x.Channel)
            .IsInEnum()
            .WithError(AuthErrors.InvalidOtpChannel);

        RuleFor(x => x.Identifier)
            .NotEmpty()
            .MaximumLength(256)
            .WithError(AuthErrors.InvalidIdentifier);
    }
}