using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Queries.GetPendingFriendRequests;

public sealed class GetPendingFriendRequestsQueryValidator : AbstractValidator<GetPendingFriendRequestsQuery>
{
    public GetPendingFriendRequestsQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Direction)
            .IsInEnum();

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50);
    }
}
