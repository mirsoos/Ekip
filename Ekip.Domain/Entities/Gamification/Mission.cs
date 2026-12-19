using System.Globalization;
using Ekip.Domain.Base;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Errors.Gamification;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Gamification;

public class Mission : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public const int MaxCodeLength = 100;
    public const int MaxTitleLength = 150;
    public const int MaxDescriptionLength = 500;

    public string Code { get; private set; } = null!;
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public MissionRecurrence Recurrence { get; private set; }
    public ReputationEventType TriggerEventType { get; private set; }
    public int TargetCount { get; private set; }
    public int RewardXp { get; private set; }
    public int RewardHonor { get; private set; }
    public Guid? RewardBadgeId { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private Mission() { }

    private Mission(
        string code,
        string title,
        string description,
        MissionRecurrence recurrence,
        ReputationEventType triggerEventType,
        int targetCount,
        int rewardXp,
        int rewardHonor,
        Guid? rewardBadgeId,
        int sortOrder,
        bool isActive)
    {
        Code = code;
        Title = title;
        Description = description;
        Recurrence = recurrence;
        TriggerEventType = triggerEventType;
        TargetCount = targetCount;
        RewardXp = rewardXp;
        RewardHonor = rewardHonor;
        RewardBadgeId = rewardBadgeId;
        SortOrder = sortOrder;
        IsActive = isActive;
    }

    public static Result<Mission> Create(
        string code,
        string title,
        string description,
        MissionRecurrence recurrence,
        ReputationEventType triggerEventType,
        int targetCount,
        int rewardXp,
        int rewardHonor,
        Guid? rewardBadgeId = null,
        int sortOrder = 0,
        bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > MaxCodeLength)
            return GamificationErrors.InvalidCode;

        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > MaxTitleLength)
            return GamificationErrors.InvalidTitle;

        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > MaxDescriptionLength)
            return GamificationErrors.InvalidDescription;

        if (targetCount <= 0)
            return GamificationErrors.InvalidMissionTarget;

        if (rewardXp < 0 || rewardHonor < 0)
            return GamificationErrors.InvalidMissionReward;

        if (rewardXp == 0 && rewardHonor == 0)
            return GamificationErrors.InvalidReputationDelta;

        return new Mission(
            code.Trim().ToLowerInvariant(),
            title.Trim(),
            description.Trim(),
            recurrence,
            triggerEventType,
            targetCount,
            rewardXp,
            rewardHonor,
            rewardBadgeId,
            sortOrder,
            isActive);
    }

    public string GetPeriodKey(DateTime utcNow) => GetPeriodKey(Recurrence, utcNow);

    public string GetPreviousPeriodKey(DateTime utcNow) => Recurrence switch
    {
        MissionRecurrence.Daily => GetPeriodKey(MissionRecurrence.Daily, utcNow.AddDays(-1)),
        MissionRecurrence.Weekly => GetPeriodKey(MissionRecurrence.Weekly, utcNow.AddDays(-7)),
        MissionRecurrence.Monthly => GetPeriodKey(
            MissionRecurrence.Monthly,
            new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-1)),
        _ => "once"
    };

    public bool IsClaimablePeriodKey(string periodKey, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(periodKey))
            return false;

        var normalized = periodKey.Trim();
        if (string.Equals(normalized, GetPeriodKey(utcNow), StringComparison.Ordinal))
            return true;

        if (Recurrence == MissionRecurrence.OneTime)
            return false;

        return string.Equals(normalized, GetPreviousPeriodKey(utcNow), StringComparison.Ordinal);
    }

    public static string GetPeriodKey(MissionRecurrence recurrence, DateTime utcNow) => recurrence switch
    {
        MissionRecurrence.OneTime => "once",
        MissionRecurrence.Daily => utcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        MissionRecurrence.Weekly => $"{ISOWeek.GetYear(utcNow):D4}-W{ISOWeek.GetWeekOfYear(utcNow):D2}",
        MissionRecurrence.Monthly => utcNow.ToString("yyyy-MM", CultureInfo.InvariantCulture),
        _ => "once"
    };
}