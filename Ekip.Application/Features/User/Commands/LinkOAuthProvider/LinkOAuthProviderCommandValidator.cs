using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.LinkOAuthProvider;

public sealed class LinkOAuthProviderCommandValidator : AbstractValidator<LinkOAuthProviderCommand>
{
    public LinkOAuthProviderCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Provider)
            .IsInEnum()
            .WithError(AuthErrors.InvalidOAuthProvider);

        RuleFor(x => x.IdToken)
            .NotEmpty()
            .MaximumLength(8192)
            .WithError(AuthErrors.InvalidOAuthIdToken);
    }
}