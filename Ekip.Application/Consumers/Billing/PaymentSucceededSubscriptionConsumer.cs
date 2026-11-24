using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Subscription;
using Ekip.Domain.Entities.Subscription;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Events.Billing;
using MassTransit;

namespace Ekip.Application.Consumers.Billing;

public sealed class PaymentSucceededSubscriptionConsumer(
    ISubscriptionRepository subscriptionRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<PaymentSucceededDomainEvent>
{
    public async Task Consume(ConsumeContext<PaymentSucceededDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        if (msg.Purpose != PaymentPurpose.SubscriptionPurchase)
            return;

        var plan = await subscriptionRepository.GetPlanByIdAsync(msg.ReferenceEntityId, ct)
            ?? throw new InvalidOperationException($"Subscription plan '{msg.ReferenceEntityId:D}' was not found.");

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var userSubscription = await subscriptionRepository.GetUserSubscriptionForUpdateAsync(msg.UserId, ct);

        if (userSubscription is null)
        {
            var createResult = UserSubscription.Create(msg.UserId, plan, msg.PaymentTransactionId, utcNow);
            if (createResult.IsFailure)
                throw new InvalidOperationException(createResult.Error.Message);

            subscriptionRepository.Add(createResult.Value);
        }
        else
        {
            var applyResult = userSubscription.ApplyPlanChange(plan, msg.PaymentTransactionId, utcNow);
            if (applyResult.IsFailure)
                throw new InvalidOperationException(applyResult.Error.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}