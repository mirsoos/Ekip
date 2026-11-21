using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Events.Support;
using MassTransit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.Notification;

public sealed class TicketAnsweredNotificationConsumer(
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<TicketAnsweredByAdminDomainEvent>
{
    public async Task Consume(ConsumeContext<TicketAnsweredByAdminDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        if (await notificationRepository.ExistsForEventAsync(
                msg.UserId,
                NotificationType.SupportTicketReplied,
                msg.MessageId,
                ct))
        {
            return;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var notificationResult = NotificationEntity.Create(
            recipientId: msg.UserId,
            type: NotificationType.SupportTicketReplied,
            title: "Support Ticket Replied",
            body: $"A support specialist replied to your ticket: '{msg.Subject}'.",
            utcNow: utcNow,
            referenceEntityId: msg.MessageId,
            deepLink: $"/support/tickets/{msg.TicketId:D}");

        if (notificationResult.IsFailure)
            throw new InvalidOperationException(notificationResult.Error.Message);

        notificationRepository.Add(notificationResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}