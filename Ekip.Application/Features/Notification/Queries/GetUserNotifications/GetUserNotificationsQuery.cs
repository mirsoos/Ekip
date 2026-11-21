using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Notification;

namespace Ekip.Application.Features.Notification.Queries.GetUserNotifications;

public sealed record GetUserNotificationsQuery(
    Guid UserId,
    bool UnreadOnly = false,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<NotificationItemDto>>;