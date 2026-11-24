using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Events.Billing;
using MassTransit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.Notification;

public sealed class PaymentSucceededNotificationConsumer(
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<PaymentSucceededDomainEvent>
{
    public async Task Consume(ConsumeContext<PaymentSucceededDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        if (await notificationRepository.ExistsForEventAsync(
                msg.UserId,
                NotificationType.PaymentSucceeded,
                msg.PaymentTransactionId,
                ct))
        {
            return;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var totalPaid = msg.WalletAmountUsed + msg.GatewayPayableAmount;

        var notificationResult = NotificationEntity.Create(
            recipientId: msg.UserId,
            type: NotificationType.PaymentSucceeded,
            title: "Payment Successful",
            body: $"Your payment of {totalPaid:0.##} {msg.Currency} ({msg.Purpose}) was completed successfully.",
            utcNow: utcNow,
            referenceEntityId: msg.PaymentTransactionId,
            deepLink: "/billing/payments");

        if (notificationResult.IsFailure)
            throw new InvalidOperationException(notificationResult.Error.Message);

        notificationRepository.Add(notificationResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}