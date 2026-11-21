using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Notification.Queries.GetUnreadNotificationsCount;

public sealed record GetUnreadNotificationsCountQuery(Guid UserId) : IQuery<int>;