using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.UpdateUserInterests;

public sealed class UpdateUserInterestsCommandValidator : AbstractValidator<UpdateUserInterestsCommand>
{
    public UpdateUserInterestsCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithError(UserErrors.ProfileNotFound);

        RuleFor(x => x.Interests)
            .NotNull().WithError(UserErrors.InvalidInterest);
    }
}