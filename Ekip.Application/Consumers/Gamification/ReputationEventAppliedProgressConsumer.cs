using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Gamification;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Events.Gamification;
using MassTransit;

namespace Ekip.Application.Consumers.Gamification;

public sealed class ReputationEventAppliedProgressConsumer(
    IGamificationRepository gamificationRepository,
    IUnitOfWork unitOfWork) : IConsumer<ReputationEventAppliedDomainEvent>
{
    public async Task Consume(ConsumeContext<ReputationEventAppliedDomainEvent> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;
        var hasChanges = false;

        var missions = await gamificationRepository.GetActiveMissionsByEventAsync(msg.EventType, ct);
        foreach (var mission in missions)
        {
            var periodKey = mission.GetPeriodKey(msg.OccurredOnUtc);
            var progress = await gamificationRepository.GetMissionProgressForUpdateAsync(
                msg.UserId,
                mission.Id,
                periodKey,
                ct);

            if (progress is null)
            {
                progress = UserMissionProgress.Create(msg.UserId, mission.Id, periodKey, mission.TargetCount);
                progress.IncrementProgress(1, msg.OccurredOnUtc);
                gamificationRepository.AddMissionProgress(progress);
                hasChanges = true;
            }
            else if (!progress.IsCompleted)
            {
                progress.IncrementProgress(1, msg.OccurredOnUtc);
                hasChanges = true;
            }
        }

        var autoBadges = await gamificationRepository.GetActiveAutomaticBadgesAsync(ct);
        if (autoBadges.Count > 0)
        {
            var unlockedIds = await gamificationRepository.GetUnlockedBadgeIdsAsync(msg.UserId, ct);
            foreach (var badge in autoBadges)
            {
                if (unlockedIds.Contains(badge.Id))
                    continue;

                if (!badge.IsConditionMet(msg.EventType, msg.CurrentLevel, msg.EventCount))
                    continue;

                gamificationRepository.AddUserBadge(
                    UserBadge.Unlock(msg.UserId, badge.Id, msg.OccurredOnUtc));
                unlockedIds.Add(badge.Id);
                hasChanges = true;
            }
        }

        if (hasChanges)
            await unitOfWork.SaveChangesAsync(ct);
    }
}
