using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Notification;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Notification.Commands.MarkNotificationAsRead;

public sealed class MarkNotificationAsReadCommandValidator : AbstractValidator<MarkNotificationAsReadCommand>
{
    public MarkNotificationAsReadCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.NotificationId)
            .NotEmpty()
            .WithError(NotificationErrors.InvalidNotificationId);
    }
}