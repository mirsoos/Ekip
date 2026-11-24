using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.RevokeSession;

public sealed class RevokeSessionCommandValidator : AbstractValidator<RevokeSessionCommand>
{
    public RevokeSessionCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.SessionId)
            .NotEmpty()
            .WithError(AuthErrors.InvalidSessionId);
    }
}