using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Events.User;
using MassTransit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.Notification;

public sealed class UserRelationChangedNotificationConsumer(
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<UserRelationChangedDomainEvent>
{
    public async Task Consume(ConsumeContext<UserRelationChangedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var (recipientId, actorId, type, title, body, deepLink) = msg.Status switch
        {
            UserRelationStatus.Pending => (
                msg.ReceiverId,
                msg.RequesterId,
                NotificationType.FollowRequestReceived,
                "New Friend Request",
                "Someone sent you a friend request.",
                $"/users/{msg.RequesterId:D}"),
            UserRelationStatus.Accepted => (
                msg.RequesterId,
                msg.ReceiverId,
                NotificationType.FollowRequestAccepted,
                "Friend Request Accepted",
                "Your friend request has been accepted.",
                $"/users/{msg.ReceiverId:D}"),
            _ => default
        };

        if (recipientId == Guid.Empty)
            return;

        if (await notificationRepository.ExistsForEventAsync(recipientId, type, msg.RelationId, ct))
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var notificationResult = NotificationEntity.Create(
            recipientId: recipientId,
            type: type,
            title: title,
            body: body,
            utcNow: utcNow,
            actorId: actorId,
            referenceEntityId: msg.RelationId,
            deepLink: deepLink);

        if (notificationResult.IsFailure)
            throw new InvalidOperationException(notificationResult.Error.Message);

        notificationRepository.Add(notificationResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}
