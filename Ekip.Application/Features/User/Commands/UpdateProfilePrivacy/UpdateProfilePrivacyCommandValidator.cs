using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.UpdateProfilePrivacy;

public sealed class UpdateProfilePrivacyCommandValidator : AbstractValidator<UpdateProfilePrivacyCommand>
{
    public UpdateProfilePrivacyCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}