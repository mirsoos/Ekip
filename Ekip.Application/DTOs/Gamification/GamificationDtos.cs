using Ekip.Domain.Enums.Gamification;

namespace Ekip.Application.DTOs.Gamification;

public sealed record UserBadgeDto(
    Guid BadgeId,
    string Code,
    string Title,
    string Description,
    string IconKey,
    BadgeConditionType ConditionType,
    ReputationEventType? TriggerEventType,
    int Threshold,
    bool IsUnlocked,
    DateTime? UnlockedAtUtc);

public sealed record UserMissionDto(
    Guid MissionId,
    string Code,
    string Title,
    string Description,
    MissionRecurrence Recurrence,
    ReputationEventType TriggerEventType,
    string PeriodKey,
    int CurrentCount,
    int TargetCount,
    int RewardXp,
    int RewardHonor,
    Guid? RewardBadgeId,
    bool IsCompleted,
    DateTime? CompletedAtUtc,
    bool IsClaimed,
    DateTime? ClaimedAtUtc);

public sealed record ClaimMissionRewardResultDto(
    Guid MissionId,
    string PeriodKey,
    int RewardXp,
    int RewardHonor,
    int TotalXp,
    int CurrentLevel,
    int TotalHonor,
    Guid? UnlockedBadgeId);
