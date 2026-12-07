using Ekip.Domain.Base;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Errors.Gamification;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Gamification;

public class Badge : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public const int MaxCodeLength = 100;
    public const int MaxTitleLength = 150;
    public const int MaxDescriptionLength = 500;
    public const int MaxIconKeyLength = 100;

    public string Code { get; private set; } = null!;
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string IconKey { get; private set; } = null!;
    public BadgeConditionType ConditionType { get; private set; }
    public ReputationEventType? TriggerEventType { get; private set; }
    public int Threshold { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private Badge() { }

    private Badge(
        string code,
        string title,
        string description,
        string iconKey,
        BadgeConditionType conditionType,
        ReputationEventType? triggerEventType,
        int threshold,
        int sortOrder,
        bool isActive)
    {
        Code = code;
        Title = title;
        Description = description;
        IconKey = iconKey;
        ConditionType = conditionType;
        TriggerEventType = triggerEventType;
        Threshold = threshold;
        SortOrder = sortOrder;
        IsActive = isActive;
    }

    public static Result<Badge> Create(
        string code,
        string title,
        string description,
        string iconKey,
        BadgeConditionType conditionType,
        ReputationEventType? triggerEventType = null,
        int threshold = 0,
        int sortOrder = 0,
        bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > MaxCodeLength)
            return GamificationErrors.InvalidCode;

        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > MaxTitleLength)
            return GamificationErrors.InvalidTitle;

        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > MaxDescriptionLength)
            return GamificationErrors.InvalidDescription;

        if (conditionType != BadgeConditionType.ManualOrMission && threshold <= 0)
            return GamificationErrors.InvalidBadgeThreshold;

        if (conditionType == BadgeConditionType.ReputationEventCount && !triggerEventType.HasValue)
            return GamificationErrors.InvalidEventType;

        return new Badge(
            code.Trim().ToLowerInvariant(),
            title.Trim(),
            description.Trim(),
            string.IsNullOrWhiteSpace(iconKey) ? "badge_default" : iconKey.Trim(),
            conditionType,
            triggerEventType,
            threshold,
            sortOrder,
            isActive);
    }

    public bool IsConditionMet(ReputationEventType eventType, int currentLevel, int eventCount) =>
        IsActive && ConditionType switch
        {
            BadgeConditionType.ReputationEventCount => TriggerEventType == eventType && eventCount >= Threshold,
            BadgeConditionType.LevelReached => currentLevel >= Threshold,
            _ => false
        };
}
