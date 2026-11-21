using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Notification.Commands.MarkAllNotificationsAsRead;

public sealed class MarkAllNotificationsAsReadCommandValidator : AbstractValidator<MarkAllNotificationsAsReadCommand>
{
    public MarkAllNotificationsAsReadCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}