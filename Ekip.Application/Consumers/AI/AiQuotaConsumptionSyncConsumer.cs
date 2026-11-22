using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Subscription;
using Ekip.Domain.Events.AI;
using MassTransit;

namespace Ekip.Application.Consumers.AI;

public sealed class AiQuotaConsumptionSyncConsumer(
    ISubscriptionRepository subscriptionRepository,
    IUnitOfWork unitOfWork) : IConsumer<AiMessageExchangedDomainEvent>
{
    public async Task Consume(ConsumeContext<AiMessageExchangedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var subscription = await subscriptionRepository.GetUserSubscriptionForUpdateAsync(message.UserId, ct);
        if (subscription is null)
            return;

        var plan = await subscriptionRepository.GetPlanByIdAsync(subscription.SubscriptionPlanId, ct)
                   ?? await subscriptionRepository.GetFreePlanAsync(ct);

        if (plan is null)
            return;

        var consumeResult = subscription.ConsumeAiMessageQuota(
            plan.Entitlements.DailyAiMessagesQuota,
            message.OccurredOnUtc);

        if (consumeResult.IsFailure)
            return;

        await unitOfWork.SaveChangesAsync(ct);
    }
}