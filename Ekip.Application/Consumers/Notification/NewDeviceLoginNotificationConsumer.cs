using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Events.User;
using MassTransit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.Notification;

public sealed class NewDeviceLoginNotificationConsumer(
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<UserLoggedInFromNewDeviceDomainEvent>
{
    public async Task Consume(ConsumeContext<UserLoggedInFromNewDeviceDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        if (await notificationRepository.ExistsForEventAsync(
                msg.UserId,
                NotificationType.NewDeviceLogin,
                msg.SessionId,
                ct))
        {
            return;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var deviceLabel = string.IsNullOrWhiteSpace(msg.DeviceName)
            ? msg.DeviceType.ToString()
            : msg.DeviceName;

        var body = string.IsNullOrWhiteSpace(msg.IpAddress)
            ? $"A new sign-in was detected on {deviceLabel}."
            : $"A new sign-in was detected on {deviceLabel} (IP: {msg.IpAddress}).";

        var notificationResult = NotificationEntity.Create(
            recipientId: msg.UserId,
            type: NotificationType.NewDeviceLogin,
            title: "New Device Login",
            body: body,
            utcNow: utcNow,
            referenceEntityId: msg.SessionId,
            deepLink: "/settings/sessions");

        if (notificationResult.IsFailure)
            throw new InvalidOperationException(notificationResult.Error.Message);

        notificationRepository.Add(notificationResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}