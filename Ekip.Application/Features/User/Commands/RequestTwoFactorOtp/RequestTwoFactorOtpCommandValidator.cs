using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.RequestTwoFactorOtp;

public sealed class RequestTwoFactorOtpCommandValidator : AbstractValidator<RequestTwoFactorOtpCommand>
{
    public RequestTwoFactorOtpCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Channel)
            .IsInEnum()
            .WithError(AuthErrors.InvalidOtpChannel);
    }
}