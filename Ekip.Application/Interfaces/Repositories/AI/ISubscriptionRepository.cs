using Ekip.Domain.Entities.Subscription;

namespace Ekip.Application.Interfaces.Repositories.Subscription;

public interface ISubscriptionRepository
{
    Task<UserSubscription?> GetUserSubscriptionForUpdateAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<SubscriptionPlan?> GetPlanByIdAsync(
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<SubscriptionPlan?> GetFreePlanAsync(CancellationToken cancellationToken = default);
    void Add(UserSubscription subscription);
}