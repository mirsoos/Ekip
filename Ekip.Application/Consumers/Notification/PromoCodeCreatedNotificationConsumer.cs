using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Events.Discount;
using MassTransit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Application.Consumers.Notification;

public sealed class PromoCodeCreatedNotificationConsumer(
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<PromoCodeCreatedDomainEvent>
{
    public async Task Consume(ConsumeContext<PromoCodeCreatedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        if (!msg.TargetUserId.HasValue)
            return;

        if (await notificationRepository.ExistsForEventAsync(
                msg.TargetUserId.Value,
                NotificationType.PromoCodeGiftReceived,
                msg.PromoCodeId,
                ct))
        {
            return;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var notificationResult = NotificationEntity.Create(
            recipientId: msg.TargetUserId.Value,
            type: NotificationType.PromoCodeGiftReceived,
            title: "Exclusive Promo Code Gift!",
            body: $"You received a {msg.DiscountPercent}% discount promo code: {msg.Code}",
            utcNow: utcNow,
            referenceEntityId: msg.PromoCodeId,
            deepLink: "/billing/promo-codes");

        if (notificationResult.IsFailure)
            throw new InvalidOperationException(notificationResult.Error.Message);

        notificationRepository.Add(notificationResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}