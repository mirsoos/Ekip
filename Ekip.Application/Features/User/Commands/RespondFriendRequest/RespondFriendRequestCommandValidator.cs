using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.RespondFriendRequest;

public sealed class RespondFriendRequestCommandValidator : AbstractValidator<RespondFriendRequestCommand>
{
    public RespondFriendRequestCommandValidator()
    {
        RuleFor(x => x.ActorUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.RequesterId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x)
            .Must(x => x.ActorUserId != x.RequesterId)
            .WithError(UserErrors.SelfRelationNotAllowed);
    }
}