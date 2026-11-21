using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Notification;

namespace Ekip.Application.Interfaces.Queries.Notification;

public interface INotificationQueries
{
    Task<CursorPagedResult<NotificationItemDto>> GetUserNotificationsAsync(
        Guid userId,
        bool unreadOnly,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}