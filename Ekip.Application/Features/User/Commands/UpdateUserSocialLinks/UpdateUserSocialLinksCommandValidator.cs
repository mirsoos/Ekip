using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.UpdateUserSocialLinks;

public sealed class UpdateUserSocialLinksCommandValidator : AbstractValidator<UpdateUserSocialLinksCommand>
{
    public UpdateUserSocialLinksCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithError(UserErrors.ProfileNotFound);

        RuleFor(x => x.Links)
            .NotNull().WithError(UserErrors.TooManySocialLinks);
    }
}