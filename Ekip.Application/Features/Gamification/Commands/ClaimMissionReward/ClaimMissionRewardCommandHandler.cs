using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Gamification;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Gamification;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Errors.Gamification;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Gamification.Commands.ClaimMissionReward;

internal sealed class ClaimMissionRewardCommandHandler(
    IGamificationRepository gamificationRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ClaimMissionRewardCommand, ClaimMissionRewardResultDto>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result<ClaimMissionRewardResultDto>> Handle(
        ClaimMissionRewardCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.ClaimMissionRewardLock(request.UserId, request.MissionId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return GamificationErrors.MissionAlreadyClaimed;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                var mission = await gamificationRepository.GetMissionByIdAsync(request.MissionId, ct);
                if (mission is null)
                    return GamificationErrors.MissionNotFound;

                if (!mission.IsActive)
                    return GamificationErrors.MissionInactive;

                var periodKey = mission.GetPeriodKey(utcNow);
                var progress = await gamificationRepository.GetMissionProgressForUpdateAsync(
                    request.UserId,
                    mission.Id,
                    periodKey,
                    ct);

                if (progress is null)
                    return GamificationErrors.MissionNotCompleted;

                var claimResult = progress.ClaimReward(utcNow);
                if (claimResult.IsFailure)
                    return claimResult.Error;

                var summary = await gamificationRepository.GetSummaryForUpdateAsync(request.UserId, ct);
                if (summary is null)
                    return UserErrors.UserNotFound;

                var applyResult = summary.ApplyReputationEvent(
                    ReputationEventType.MissionCompleted,
                    mission.RewardXp,
                    mission.RewardHonor,
                    utcNow);

                if (applyResult.IsFailure)
                    return applyResult.Error;

                var ledgerResult = ReputationLedger.Create(
                    userId: request.UserId,
                    eventType: ReputationEventType.MissionCompleted,
                    xpDelta: mission.RewardXp,
                    xpBalanceAfter: summary.TotalXp,
                    honorDelta: mission.RewardHonor,
                    honorBalanceAfter: summary.TotalHonor,
                    idempotencyKey: progress.Id,
                    actorId: request.UserId,
                    description: $"Mission completed: {mission.Title}",
                    referenceEntityType: nameof(Mission),
                    referenceEntityId: mission.Id);

                if (ledgerResult.IsFailure)
                    return ledgerResult.Error;

                gamificationRepository.AddLedgerEntry(ledgerResult.Value);

                Guid? unlockedBadgeId = null;
                if (mission.RewardBadgeId.HasValue &&
                    !await gamificationRepository.UserHasBadgeAsync(request.UserId, mission.RewardBadgeId.Value, ct))
                {
                    gamificationRepository.AddUserBadge(
                        UserBadge.Unlock(request.UserId, mission.RewardBadgeId.Value, utcNow, mission.Id));
                    unlockedBadgeId = mission.RewardBadgeId.Value;
                }

                await unitOfWork.SaveChangesAsync(ct);

                return Result<ClaimMissionRewardResultDto>.Success(new ClaimMissionRewardResultDto(
                    mission.Id,
                    periodKey,
                    mission.RewardXp,
                    mission.RewardHonor,
                    summary.TotalXp,
                    summary.CurrentLevel,
                    summary.TotalHonor,
                    unlockedBadgeId));
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}
