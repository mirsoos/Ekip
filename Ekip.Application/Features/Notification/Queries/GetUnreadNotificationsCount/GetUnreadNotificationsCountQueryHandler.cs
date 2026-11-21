using Ekip.Application.Contracts;
using Ekip.Application.Interfaces.Queries.Notification;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Notification.Queries.GetUnreadNotificationsCount;

internal sealed class GetUnreadNotificationsCountQueryHandler(INotificationQueries notificationQueries)
    : IQueryHandler<GetUnreadNotificationsCountQuery, int>
{
    public async Task<Result<int>> Handle(
        GetUnreadNotificationsCountQuery request,
        CancellationToken cancellationToken)
    {
        var count = await notificationQueries.GetUnreadCountAsync(request.UserId, cancellationToken);
        return count;
    }
}