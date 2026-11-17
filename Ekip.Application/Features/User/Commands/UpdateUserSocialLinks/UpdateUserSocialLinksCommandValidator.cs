using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.UpdateUserSocialLinks;

public sealed class UpdateUserSocialLinksCommandValidator : AbstractValidator<UpdateUserSocialLinksCommand>
{
    public UpdateUserSocialLinksCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Links)
            .NotNull()
            .WithError(UserErrors.InvalidSocialLink);

        RuleFor(x => x.Links)
            .Must(links => links is null || links.Count <= 10)
            .WithError(UserErrors.TooManySocialLinks);

        RuleForEach(x => x.Links)
            .Must(l => l is not null && !string.IsNullOrWhiteSpace(l.Platform) && !string.IsNullOrWhiteSpace(l.Url))
            .WithError(UserErrors.InvalidSocialLink);
    }
}