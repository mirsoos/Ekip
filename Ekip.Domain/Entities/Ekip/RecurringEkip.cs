using Ekip.Domain.Base;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Events.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Ekip;

public class RecurringEkip : BaseEntity, IAggregateRoot, IAuditableEntity, ISoftDeletable
{
    public Guid CreatorId { get; private set; }
    public Guid SourceEkipId { get; private set; }
    public RecurrenceFrequency Frequency { get; private set; }
    public int JoinDeadlineOffsetHours { get; private set; }
    public int OccurrencesCount { get; private set; }
    public int? MaxOccurrences { get; private set; }
    public DateTime LastEventDateTimeUtc { get; private set; }
    public DateTime? EndsAtUtc { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }

    private RecurringEkip() { }

    private RecurringEkip(
        Guid creatorId,
        Guid sourceEkipId,
        RecurrenceFrequency frequency,
        int joinDeadlineOffsetHours,
        int? maxOccurrences,
        DateTime initialEventDateTimeUtc,
        DateTime? endsAtUtc,
        DateTime createdAtUtc)
    {
        CreatorId = creatorId;
        SourceEkipId = sourceEkipId;
        Frequency = frequency;
        JoinDeadlineOffsetHours = joinDeadlineOffsetHours;
        OccurrencesCount = 1; // اولین اکیپ، همان اکیپ مادر است
        MaxOccurrences = maxOccurrences;
        LastEventDateTimeUtc = initialEventDateTimeUtc;
        EndsAtUtc = endsAtUtc;
        IsActive = true;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<RecurringEkip> Create(
        Guid creatorId,
        Guid sourceEkipId,
        RecurrenceFrequency frequency,
        int joinDeadlineOffsetHours,
        DateTime initialEventDateTimeUtc,
        DateTime utcNow,
        int? maxOccurrences = null,
        DateTime? endsAtUtc = null)
    {
        if (creatorId == Guid.Empty) throw new ArgumentException("CreatorId cannot be empty.", nameof(creatorId));
        if (sourceEkipId == Guid.Empty) throw new ArgumentException("SourceEkipId cannot be empty.", nameof(sourceEkipId));

        if (!Enum.IsDefined(frequency))
            return EkipErrors.InvalidLifecycleTransition;

        if (joinDeadlineOffsetHours is < 1 or > 168)
            return EkipErrors.InvalidJoinDeadlineOffset;

        if (maxOccurrences.HasValue && maxOccurrences.Value < 2)
            return EkipErrors.InvalidMaxOccurrences;

        if (endsAtUtc.HasValue && endsAtUtc.Value <= initialEventDateTimeUtc)
            return EkipErrors.InvalidRecurrenceEndDate;

        var recurring = new RecurringEkip(
            creatorId,
            sourceEkipId,
            frequency,
            joinDeadlineOffsetHours,
            maxOccurrences,
            initialEventDateTimeUtc,
            endsAtUtc,
            utcNow);

        recurring.AddDomainEvent(new RecurringEkipCreatedDomainEvent(
            recurring.Id,
            recurring.CreatorId,
            recurring.SourceEkipId,
            recurring.Frequency,
            utcNow));

        return recurring;
    }

    public Result<DateTime> SpawnNextOccurrence(DateTime utcNow)
    {
        if (!IsActive)
            return EkipErrors.RecurringPatternInactive;

        if (MaxOccurrences.HasValue && OccurrencesCount >= MaxOccurrences.Value)
        {
            Deactivate(utcNow);
            return EkipErrors.RecurringPatternInactive;
        }

        var nextEventDateTime = Frequency switch
        {
            RecurrenceFrequency.Daily => LastEventDateTimeUtc.AddDays(1),
            RecurrenceFrequency.Weekly => LastEventDateTimeUtc.AddDays(7),
            RecurrenceFrequency.BiWeekly => LastEventDateTimeUtc.AddDays(14),
            RecurrenceFrequency.Monthly => LastEventDateTimeUtc.AddMonths(1),
            _ => LastEventDateTimeUtc.AddDays(7)
        };

        if (EndsAtUtc.HasValue && nextEventDateTime > EndsAtUtc.Value)
        {
            Deactivate(utcNow);
            return EkipErrors.RecurringPatternInactive;
        }

        OccurrencesCount++;
        LastEventDateTimeUtc = nextEventDateTime;
        UpdatedAtUtc = utcNow;

        // اگر به سقف رسید، همین لحظه غیرفعال می‌شود
        if (MaxOccurrences.HasValue && OccurrencesCount >= MaxOccurrences.Value)
        {
            IsActive = false;
        }

        AddDomainEvent(new RecurringEkipOccurrenceSpawnedDomainEvent(
            Id,
            SourceEkipId,
            OccurrencesCount,
            nextEventDateTime,
            utcNow));

        return nextEventDateTime;
    }

    public Result Deactivate(DateTime utcNow)
    {
        if (!IsActive)
            return Result.Success();

        IsActive = false;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new RecurringEkipDeactivatedDomainEvent(Id, utcNow));
        return Result.Success();
    }

    public Result Activate(DateTime utcNow)
    {
        if (IsActive)
            return Result.Success();

        if (MaxOccurrences.HasValue && OccurrencesCount >= MaxOccurrences.Value)
            return EkipErrors.RecurringPatternInactive;

        if (EndsAtUtc.HasValue && EndsAtUtc.Value <= utcNow)
            return EkipErrors.RecurringPatternInactive;

        IsActive = true;
        UpdatedAtUtc = utcNow;
        return Result.Success();
    }
}