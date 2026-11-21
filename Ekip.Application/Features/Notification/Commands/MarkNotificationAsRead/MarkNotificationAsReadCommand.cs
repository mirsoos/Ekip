using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Notification.Commands.MarkNotificationAsRead;

public sealed record MarkNotificationAsReadCommand(
    Guid UserId,
    Guid NotificationId) : ICommand;