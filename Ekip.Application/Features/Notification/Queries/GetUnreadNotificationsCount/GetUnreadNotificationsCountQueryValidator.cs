using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Notification.Queries.GetUnreadNotificationsCount;

public sealed class GetUnreadNotificationsCountQueryValidator : AbstractValidator<GetUnreadNotificationsCountQuery>
{
    public GetUnreadNotificationsCountQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}