using Ekip.Application.Contracts;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Notification.Commands.MarkAllNotificationsAsRead;

internal sealed class MarkAllNotificationsAsReadCommandHandler(
    INotificationRepository notificationRepository,
    TimeProvider timeProvider) : ICommandHandler<MarkAllNotificationsAsReadCommand, int>
{
    public async Task<Result<int>> Handle(
        MarkAllNotificationsAsReadCommand request,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var updatedCount = await notificationRepository.MarkAllAsReadAsync(
            request.UserId,
            utcNow,
            cancellationToken);

        return updatedCount;
    }
}