using Ekip.Domain.Base;
using Ekip.Domain.Errors.Gamification;
using Ekip.Domain.Events.Gamification;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Gamification;

public class UserMissionProgress : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public const int MaxPeriodKeyLength = 32;

    public Guid UserId { get; private set; }
    public Guid MissionId { get; private set; }
    public string PeriodKey { get; private set; } = null!;
    public int CurrentCount { get; private set; }
    public int TargetCount { get; private set; }
    public bool IsCompleted { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public bool IsClaimed { get; private set; }
    public DateTime? ClaimedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private UserMissionProgress() { }

    private UserMissionProgress(
        Guid userId,
        Guid missionId,
        string periodKey,
        int targetCount)
    {
        UserId = userId;
        MissionId = missionId;
        PeriodKey = periodKey;
        TargetCount = targetCount;
    }

    public static UserMissionProgress Create(
        Guid userId,
        Guid missionId,
        string periodKey,
        int targetCount)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));
        if (missionId == Guid.Empty)
            throw new ArgumentException("MissionId cannot be empty.", nameof(missionId));
        if (string.IsNullOrWhiteSpace(periodKey) || periodKey.Length > MaxPeriodKeyLength)
            throw new ArgumentException("PeriodKey is invalid.", nameof(periodKey));
        if (targetCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(targetCount));

        return new UserMissionProgress(userId, missionId, periodKey, targetCount);
    }

    public void IncrementProgress(int delta, DateTime utcNow)
    {
        if (delta <= 0 || IsCompleted)
            return;

        CurrentCount = Math.Min(TargetCount, CurrentCount + delta);

        if (CurrentCount >= TargetCount)
        {
            IsCompleted = true;
            CompletedAtUtc = utcNow;
            AddDomainEvent(new MissionCompletedDomainEvent(UserId, MissionId, PeriodKey, utcNow));
        }
    }

    public Result ClaimReward(DateTime utcNow)
    {
        if (!IsCompleted)
            return GamificationErrors.MissionNotCompleted;

        if (IsClaimed)
            return GamificationErrors.MissionAlreadyClaimed;

        IsClaimed = true;
        ClaimedAtUtc = utcNow;
        return Result.Success();
    }
}
