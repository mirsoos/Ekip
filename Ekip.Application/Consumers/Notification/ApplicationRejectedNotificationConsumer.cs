using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Events.EkipApplication;
using MassTransit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.Notification;

public sealed class ApplicationRejectedNotificationConsumer(
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<ApplicationRejectedDomainEvent>
{
    public async Task Consume(ConsumeContext<ApplicationRejectedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        if (await notificationRepository.ExistsForEventAsync(
                msg.ApplicantId,
                NotificationType.EkipApplicationRejected,
                msg.ApplicationId,
                ct))
        {
            return;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var notificationResult = NotificationEntity.Create(
            recipientId: msg.ApplicantId,
            type: NotificationType.EkipApplicationRejected,
            title: "Application Update",
            body: "Your application to join the ekip was not approved by the host.",
            utcNow: utcNow,
            referenceEntityId: msg.ApplicationId,
            deepLink: $"/ekips/{msg.EkipId:D}");

        if (notificationResult.IsFailure)
            throw new InvalidOperationException(notificationResult.Error.Message);

        notificationRepository.Add(notificationResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}