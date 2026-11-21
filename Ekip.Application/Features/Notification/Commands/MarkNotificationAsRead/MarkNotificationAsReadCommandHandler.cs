using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Errors.Notification;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Notification.Commands.MarkNotificationAsRead;

internal sealed class MarkNotificationAsReadCommandHandler(
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<MarkNotificationAsReadCommand>
{
    public async Task<Result> Handle(
        MarkNotificationAsReadCommand request,
        CancellationToken cancellationToken)
    {
        var notification = await notificationRepository.GetByIdAsync(request.NotificationId, cancellationToken);
        if (notification is null)
            return NotificationErrors.NotificationNotFound;

        if (notification.RecipientId != request.UserId)
            return NotificationErrors.UnauthorizedAccess;

        if (notification.IsRead)
            return Result.Success();

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        notification.MarkAsRead(utcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}