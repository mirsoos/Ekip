using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Notification;
using Ekip.Application.Interfaces.Queries.Notification;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Notification.Queries.GetUserNotifications;

internal sealed class GetUserNotificationsQueryHandler(INotificationQueries notificationQueries)
    : IQueryHandler<GetUserNotificationsQuery, CursorPagedResult<NotificationItemDto>>
{
    public async Task<Result<CursorPagedResult<NotificationItemDto>>> Handle(
        GetUserNotificationsQuery request,
        CancellationToken cancellationToken)
    {
        var result = await notificationQueries.GetUserNotificationsAsync(
            request.UserId,
            request.UnreadOnly,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        return result;
    }
}