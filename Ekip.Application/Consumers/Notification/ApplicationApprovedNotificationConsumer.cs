using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Events.EkipApplication;
using MassTransit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.Notification;

public sealed class ApplicationApprovedNotificationConsumer(
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<ApplicationApprovedDomainEvent>
{
    public async Task Consume(ConsumeContext<ApplicationApprovedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        if (await notificationRepository.ExistsForEventAsync(
                msg.ApplicantId,
                NotificationType.EkipApplicationApproved,
                msg.ApplicationId,
                ct))
        {
            return;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var notificationResult = NotificationEntity.Create(
            recipientId: msg.ApplicantId,
            type: NotificationType.EkipApplicationApproved,
            title: "Application Approved!",
            body: "Your application to join the ekip has been approved.",
            utcNow: utcNow,
            referenceEntityId: msg.ApplicationId,
            deepLink: $"/ekips/{msg.EkipId:D}");

        if (notificationResult.IsFailure)
            throw new InvalidOperationException(notificationResult.Error.Message);

        notificationRepository.Add(notificationResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}