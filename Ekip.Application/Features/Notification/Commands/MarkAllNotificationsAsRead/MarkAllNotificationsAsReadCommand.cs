using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Notification.Commands.MarkAllNotificationsAsRead;

public sealed record MarkAllNotificationsAsReadCommand(Guid UserId) : ICommand<int>;