using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Events.User;
using MassTransit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.Notification;

public sealed class TokenReuseDetectedNotificationConsumer(
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<UserTokenReuseDetectedDomainEvent>
{
    public async Task Consume(ConsumeContext<UserTokenReuseDetectedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        if (await notificationRepository.ExistsForEventAsync(
                msg.UserId,
                NotificationType.SecurityAlert,
                msg.EventId,
                ct))
        {
            return;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var notificationResult = NotificationEntity.Create(
            recipientId: msg.UserId,
            type: NotificationType.SecurityAlert,
            title: "Security Alert: Suspicious Activity",
            body: "Suspicious session activity was detected. All your active sessions have been signed out for your protection.",
            utcNow: utcNow,
            referenceEntityId: msg.EventId,
            deepLink: "/settings/security");

        if (notificationResult.IsFailure)
            throw new InvalidOperationException(notificationResult.Error.Message);

        notificationRepository.Add(notificationResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}