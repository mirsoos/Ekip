using Ekip.Domain.Enums.Notification;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Interfaces.Repositories.Notification;

public interface INotificationRepository
{
    void Add(NotificationEntity notification);
    void AddRange(IEnumerable<NotificationEntity> notifications);
    Task<NotificationEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsForEventAsync(
        Guid recipientId,
        NotificationType type,
        Guid referenceEntityId,
        CancellationToken cancellationToken = default);
    Task<int> MarkAllAsReadAsync(Guid recipientId, DateTime utcNow, CancellationToken cancellationToken = default);
}