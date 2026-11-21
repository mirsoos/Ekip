using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Enums.Notification;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Persistence.Repositories.Notification;

internal sealed class NotificationRepository(EkipDbContext dbContext) : INotificationRepository
{
    public void Add(NotificationEntity notification)
    {
        dbContext.Set<NotificationEntity>().Add(notification);
    }

    public void AddRange(IEnumerable<NotificationEntity> notifications)
    {
        dbContext.Set<NotificationEntity>().AddRange(notifications);
    }

    public Task<NotificationEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<NotificationEntity>()
            .FirstOrDefaultAsync(n => n.Id == id, cancellationToken);
    }

    public Task<bool> ExistsForEventAsync(
        Guid recipientId,
        NotificationType type,
        Guid referenceEntityId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<NotificationEntity>()
            .AsNoTracking()
            .AnyAsync(
                n => n.RecipientId == recipientId &&
                     n.Type == type &&
                     n.ReferenceEntityId == referenceEntityId,
                cancellationToken);
    }

    public Task<int> MarkAllAsReadAsync(Guid recipientId, DateTime utcNow, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<NotificationEntity>()
            .Where(n => n.RecipientId == recipientId && !n.IsRead)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(n => n.IsRead, true)
                .SetProperty(n => n.ReadAtUtc, utcNow),
                cancellationToken);
    }
}