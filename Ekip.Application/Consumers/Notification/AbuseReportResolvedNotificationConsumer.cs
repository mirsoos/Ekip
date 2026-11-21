using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Enums.Moderation;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Events.Moderation;
using MassTransit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.Notification;

public sealed class AbuseReportResolvedNotificationConsumer(
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<AbuseReportResolvedDomainEvent>
{
    public async Task Consume(ConsumeContext<AbuseReportResolvedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        if (await notificationRepository.ExistsForEventAsync(
                msg.ReporterId,
                NotificationType.AbuseReportStatusUpdated,
                msg.ReportId,
                ct))
        {
            return;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var bodyText = msg.ResolutionStatus == AbuseReportStatus.ResolvedPenalized
            ? "Your abuse report was reviewed and disciplinary action has been taken."
            : "Your abuse report was reviewed by our moderation team.";

        var notificationResult = NotificationEntity.Create(
            recipientId: msg.ReporterId,
            type: NotificationType.AbuseReportStatusUpdated,
            title: "Abuse Report Reviewed",
            body: bodyText,
            utcNow: utcNow,
            referenceEntityId: msg.ReportId,
            deepLink: $"/moderation/reports/{msg.ReportId:D}");

        if (notificationResult.IsFailure)
            throw new InvalidOperationException(notificationResult.Error.Message);

        notificationRepository.Add(notificationResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}