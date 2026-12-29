using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.UpdateDevicePushToken;

public sealed class UpdateDevicePushTokenCommandValidator : AbstractValidator<UpdateDevicePushTokenCommand>
{
    public UpdateDevicePushTokenCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.SessionId)
            .NotEmpty()
            .WithError(AuthErrors.SessionNotFound);

        RuleFor(x => x.FcmPushToken)
            .MaximumLength(512)
            .When(x => x.FcmPushToken is not null)
            .WithError(AuthErrors.InvalidPushToken);
    }
}