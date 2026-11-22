using Ekip.Application.Interfaces.Repositories.Subscription;
using Ekip.Domain.Entities.Subscription;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Subscription;

internal sealed class SubscriptionRepository(EkipDbContext dbContext) : ISubscriptionRepository
{
    public async Task<UserSubscription?> GetUserSubscriptionForUpdateAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM user_subscription WHERE user_id = {userId} FOR UPDATE",
            cancellationToken);

        return await dbContext.UserSubscriptions
            .FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
    }

    public async Task<SubscriptionPlan?> GetPlanByIdAsync(
        Guid planId,
        CancellationToken cancellationToken = default)
        => await dbContext.SubscriptionPlans
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == planId, cancellationToken);

    public async Task<SubscriptionPlan?> GetFreePlanAsync(CancellationToken cancellationToken = default)
        => await dbContext.SubscriptionPlans
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Code == "FREE_TIER" && p.IsActive, cancellationToken);

    public void Add(UserSubscription subscription) => dbContext.UserSubscriptions.Add(subscription);
}