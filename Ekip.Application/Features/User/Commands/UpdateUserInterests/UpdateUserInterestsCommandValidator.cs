using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.UpdateUserInterests;

public sealed class UpdateUserInterestsCommandValidator : AbstractValidator<UpdateUserInterestsCommand>
{
    public UpdateUserInterestsCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Interests)
            .NotNull()
            .WithError(UserErrors.InvalidInterest);

        RuleFor(x => x.Interests)
            .Must(interests => interests is null || interests.Count <= 20)
            .WithError(UserErrors.TooManyInterests);

        RuleForEach(x => x.Interests)
            .NotEmpty()
            .WithError(UserErrors.InvalidInterest)
            .MaximumLength(100)
            .WithError(UserErrors.InvalidInterest);
    }
}