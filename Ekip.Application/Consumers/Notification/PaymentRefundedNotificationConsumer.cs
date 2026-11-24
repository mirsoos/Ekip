using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Events.Billing;
using MassTransit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.Notification;

public sealed class PaymentRefundedNotificationConsumer(
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<PaymentRefundedDomainEvent>
{
    public async Task Consume(ConsumeContext<PaymentRefundedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        if (await notificationRepository.ExistsForEventAsync(
                msg.UserId,
                NotificationType.PaymentRefunded,
                msg.PaymentTransactionId,
                ct))
        {
            return;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var notificationResult = NotificationEntity.Create(
            recipientId: msg.UserId,
            type: NotificationType.PaymentRefunded,
            title: "Payment Refunded",
            body: $"A refund of {msg.RefundedAmount:0.##} {msg.Currency} has been credited to your wallet.",
            utcNow: utcNow,
            referenceEntityId: msg.PaymentTransactionId,
            deepLink: "/billing/wallets");

        if (notificationResult.IsFailure)
            throw new InvalidOperationException(notificationResult.Error.Message);

        notificationRepository.Add(notificationResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}