using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.UnlinkOAuthProvider;

public sealed class UnlinkOAuthProviderCommandValidator : AbstractValidator<UnlinkOAuthProviderCommand>
{
    public UnlinkOAuthProviderCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Provider)
            .IsInEnum()
            .WithError(AuthErrors.InvalidOAuthProvider);
    }
}