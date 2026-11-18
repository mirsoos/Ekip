using Ekip.Domain.Base;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Events.Ekip;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.Ekip;

namespace Ekip.Domain.Entities.Ekip;

public class Ekip : BaseEntity, IAggregateRoot, IAuditableEntity, ISoftDeletable
{
    public Guid IdempotencyKey { get; private set; }
    public Guid CreatorId { get; private set; }
    public Guid? RecurringEkipId { get; private set; }
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public EkipCategory Category { get; private set; }
    public string SubCategory { get; private set; } = null!;
    public Guid CityId { get; private set; }
    public Guid? SponsoredPlaceId { get; private set; }
    public GeoLocation ExactLocationPoint { get; private set; } = null!;
    public GeoLocation PublicMapPoint { get; private set; } = null!;
    public string LocationName { get; private set; } = null!;
    public string AddressDetail { get; private set; } = null!;
    public bool IsDetailsPrivate { get; private set; }
    public EkipComposition HostComposition { get; private set; }
    public int MinMembers { get; private set; }
    public int? MaxMembers { get; private set; }
    public int ApprovedMembersCount { get; private set; }
    public decimal? EstimatedCost { get; private set; }
    public DateTime EventDateTimeUtc { get; private set; }
    public double DurationHours { get; private set; }
    public DateTime EventEndDateTimeUtc => EventDateTimeUtc.AddHours(DurationHours);
    public DateTime JoinDeadlineUtc { get; private set; }
    public EkipJoinCriteria JoinCriteria { get; private set; } = null!;
    public int ViewsCount { get; private set; }
    public EkipModerationStatus ModerationStatus { get; private set; } = EkipModerationStatus.PendingByAI;
    public EkipLifecycleStatus LifecycleStatus { get; private set; }
    public DateTime? CanceledAtUtc { get; private set; }
    public string? CancellationReason { get; private set; }
    public QuorumStatus QuorumStatus { get; private set; } = QuorumStatus.None;
    public DateTime? QuorumDecisionDeadlineUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }

    private readonly List<EkipHostCompanion> _hostCompanions = [];
    public IReadOnlyCollection<EkipHostCompanion> HostCompanions => _hostCompanions.AsReadOnly();

    private readonly List<string> _tags = [];
    public IReadOnlyCollection<string> Tags => _tags.AsReadOnly();

    private readonly List<Guid> _mediaAssetIds = [];
    public IReadOnlyCollection<Guid> MediaAssetIds => _mediaAssetIds.AsReadOnly();

    private Ekip() { }

    private Ekip(
        Guid idempotencyKey,
        Guid creatorId,
        string title,
        string description,
        EkipCategory category,
        string subCategory,
        Guid cityId,
        GeoLocation exactLocationPoint,
        GeoLocation publicMapPoint,
        string locationName,
        string addressDetail,
        bool isDetailsPrivate,
        EkipComposition hostComposition,
        int minMembers,
        int? maxMembers,
        decimal? estimatedCost,
        DateTime eventDateTimeUtc,
        double durationHours,
        DateTime joinDeadlineUtc,
        EkipJoinCriteria joinCriteria,
        EkipLifecycleStatus lifecycleStatus,
        int initialApprovedMembersCount,
        Guid? recurringEkipId,
        Guid? sponsoredPlaceId,
        DateTime createdAtUtc)
    {
        IdempotencyKey = idempotencyKey;
        CreatorId = creatorId;
        Title = title;
        Description = description;
        Category = category;
        SubCategory = subCategory;
        CityId = cityId;
        ExactLocationPoint = exactLocationPoint;
        PublicMapPoint = publicMapPoint;
        LocationName = locationName;
        AddressDetail = addressDetail;
        IsDetailsPrivate = isDetailsPrivate;
        HostComposition = hostComposition;
        MinMembers = minMembers;
        MaxMembers = maxMembers;
        EstimatedCost = estimatedCost;
        EventDateTimeUtc = eventDateTimeUtc;
        DurationHours = durationHours;
        JoinDeadlineUtc = joinDeadlineUtc;
        JoinCriteria = joinCriteria;
        LifecycleStatus = lifecycleStatus;
        ApprovedMembersCount = initialApprovedMembersCount;
        RecurringEkipId = recurringEkipId;
        SponsoredPlaceId = sponsoredPlaceId;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<Ekip> Create(
        Guid idempotencyKey,
        Guid creatorId,
        string title,
        string description,
        EkipCategory category,
        string subCategory,
        Guid cityId,
        GeoLocation exactLocationPoint,
        string locationName,
        string addressDetail,
        bool isDetailsPrivate,
        EkipComposition hostComposition,
        int minMembers,
        int? maxMembers,
        DateTime eventDateTimeUtc,
        double durationHours,
        DateTime joinDeadlineUtc,
        EkipJoinCriteria joinCriteria,
        DateTime utcNow,
        decimal? estimatedCost = null,
        Guid? recurringEkipId = null,
        Guid? sponsoredPlaceId = null,
        IEnumerable<Guid>? hostCompanionUserIds = null,
        IEnumerable<string>? tags = null,
        IEnumerable<Guid>? mediaAssetIds = null)
    {
        if (idempotencyKey == Guid.Empty) throw new ArgumentException("IdempotencyKey cannot be empty.", nameof(idempotencyKey));
        if (creatorId == Guid.Empty) throw new ArgumentException("CreatorId cannot be empty.", nameof(creatorId));
        if (cityId == Guid.Empty) throw new ArgumentException("CityId cannot be empty.", nameof(cityId));
        ArgumentNullException.ThrowIfNull(exactLocationPoint);
        ArgumentNullException.ThrowIfNull(joinCriteria);

        List<Error>? errors = null;

        var normalizedTitle = title?.Trim() ?? string.Empty;
        if (normalizedTitle.Length is < 3 or > 100)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidTitle);
        }

        var normalizedDescription = description?.Trim() ?? string.Empty;
        if (normalizedDescription.Length is < 10 or > 2000)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidDescription);
        }

        if (!Enum.IsDefined(category))
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidCategory);
        }

        var normalizedSubCategory = subCategory?.Trim() ?? string.Empty;
        if (normalizedSubCategory.Length is < 2 or > 50)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidSubCategory);
        }

        var normalizedLocationName = locationName?.Trim() ?? string.Empty;
        if (normalizedLocationName.Length is < 2 or > 100)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidLocationName);
        }

        var normalizedAddressDetail = addressDetail?.Trim() ?? string.Empty;
        if (normalizedAddressDetail.Length is < 5 or > 500)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidAddressDetail);
        }

        if (minMembers < 2)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidMinMembers);
        }

        var companionList = hostCompanionUserIds?.Distinct().ToList() ?? [];

        if (maxMembers.HasValue && (maxMembers.Value < minMembers || 1 + companionList.Count > maxMembers.Value))
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidMaxMembers);
        }

        if (estimatedCost.HasValue && estimatedCost.Value < 0)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidEstimatedCost);
        }

        if (eventDateTimeUtc <= utcNow)
        {
            errors ??= [];
            errors.Add(EkipErrors.EventMustBeInFuture);
        }

        if (durationHours is < 0.5 or > 168.0)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidDurationHours);
        }

        if (joinDeadlineUtc <= utcNow || joinDeadlineUtc > eventDateTimeUtc)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidJoinDeadline);
        }

        if (companionList.Contains(creatorId))
        {
            errors ??= [];
            errors.Add(EkipErrors.HostCannotBeCompanion);
        }

        if (!Enum.IsDefined(hostComposition))
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidHostComposition);
        }
        else
        {
            var isValidCompanionsCount = hostComposition switch
            {
                EkipComposition.Solo => companionList.Count == 0,
                EkipComposition.Couple => companionList.Count == 1,
                EkipComposition.Group => companionList.Count >= 2,
                _ => false
            };

            if (!isValidCompanionsCount)
            {
                errors ??= [];
                errors.Add(EkipErrors.InvalidHostCompanionsCount);
            }
        }

        var rawTags = tags?.Select(t => t.Trim().ToLowerInvariant()).Where(t => !string.IsNullOrWhiteSpace(t)).Distinct().ToList() ?? [];
        if (rawTags.Count > 10)
        {
            errors ??= [];
            errors.Add(EkipErrors.TooManyTags);
        }
        else if (rawTags.Any(t => t.Length is < 2 or > 30))
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidTag);
        }

        var rawMedia = mediaAssetIds?.Distinct().ToList() ?? [];
        if (rawMedia.Count > 5)
        {
            errors ??= [];
            errors.Add(EkipErrors.TooManyMediaAssets);
        }

        if (errors is not null)
        {
            return errors.Count == 1 ? errors[0] : new ValidationError(errors);
        }

        var publicMapPoint = isDetailsPrivate
            ? exactLocationPoint.CreateJitteredPoint(300, 500)
            : exactLocationPoint;

        var initialLifecycle = hostComposition == EkipComposition.Solo
            ? EkipLifecycleStatus.Published
            : EkipLifecycleStatus.WaitingHostCompanions;

        var ekip = new Ekip(
            idempotencyKey,
            creatorId,
            normalizedTitle,
            normalizedDescription,
            category,
            normalizedSubCategory,
            cityId,
            exactLocationPoint,
            publicMapPoint,
            normalizedLocationName,
            normalizedAddressDetail,
            isDetailsPrivate,
            hostComposition,
            minMembers,
            maxMembers,
            estimatedCost,
            eventDateTimeUtc,
            durationHours,
            joinDeadlineUtc,
            joinCriteria,
            initialLifecycle,
            initialApprovedMembersCount: 1,
            recurringEkipId,
            sponsoredPlaceId,
            utcNow);

        foreach (var companionId in companionList)
        {
            var companionResult = EkipHostCompanion.Create(ekip.Id, companionId, utcNow);
            if (companionResult.IsFailure) return companionResult.Error;
            ekip._hostCompanions.Add(companionResult.Value);
        }

        ekip._tags.AddRange(rawTags);
        ekip._mediaAssetIds.AddRange(rawMedia);

        ekip.AddDomainEvent(new EkipCreatedDomainEvent(ekip.Id, ekip.CreatorId, ekip.CityId, ekip.EventDateTimeUtc, utcNow));

        if (ekip.LifecycleStatus == EkipLifecycleStatus.Published)
        {
            ekip.AddDomainEvent(new EkipPublishedDomainEvent(ekip.Id, ekip.CityId, ekip.EventDateTimeUtc, utcNow));
        }

        return ekip;
    }

    public Result RespondHostCompanion(Guid companionUserId, HostCompanionStatus response, DateTime utcNow)
    {
        if (LifecycleStatus is EkipLifecycleStatus.Canceled or EkipLifecycleStatus.Completed)
            return EkipErrors.InvalidLifecycleTransition;

        var companion = _hostCompanions.FirstOrDefault(c => c.CompanionUserId == companionUserId);
        if (companion is null)
            return EkipErrors.HostCompanionNotFound;

        var responseResult = response switch
        {
            HostCompanionStatus.Accepted => companion.Accept(utcNow),
            HostCompanionStatus.Declined => companion.Decline(utcNow),
            HostCompanionStatus.ReportedAsUnwanted => companion.ReportAsUnwanted(utcNow),
            _ => EkipErrors.UnauthorizedCompanionAction
        };

        if (responseResult.IsFailure)
            return responseResult.Error;

        UpdatedAtUtc = utcNow;

        if (response == HostCompanionStatus.Accepted)
        {
            ApprovedMembersCount++;

            if (_hostCompanions.All(c => c.CompanionStatus == HostCompanionStatus.Accepted))
            {
                LifecycleStatus = MaxMembers.HasValue && ApprovedMembersCount >= MaxMembers.Value
                    ? EkipLifecycleStatus.Full
                    : EkipLifecycleStatus.Published;

                AddDomainEvent(new EkipPublishedDomainEvent(Id, CityId, EventDateTimeUtc, utcNow));
            }
        }
        else
        {
            Cancel("Host companion declined the invitation.", utcNow);
        }

        return Result.Success();
    }

    public Result Cancel(string reason, DateTime utcNow)
    {
        if (LifecycleStatus == EkipLifecycleStatus.Canceled)
            return EkipErrors.AlreadyCanceled;

        if (LifecycleStatus == EkipLifecycleStatus.Completed)
            return EkipErrors.CannotCancelCompletedEkip;

        if (string.IsNullOrWhiteSpace(reason))
            return EkipErrors.CancellationReasonRequired;

        var isLateCancellation = utcNow >= JoinDeadlineUtc;

        LifecycleStatus = EkipLifecycleStatus.Canceled;
        CancellationReason = reason.Trim();
        CanceledAtUtc = utcNow;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new EkipCanceledDomainEvent(Id, CreatorId, CancellationReason, isLateCancellation, utcNow));

        return Result.Success();
    }

    public Result Complete(DateTime utcNow)
    {
        if (LifecycleStatus == EkipLifecycleStatus.Completed)
            return EkipErrors.AlreadyCompleted;

        if (LifecycleStatus == EkipLifecycleStatus.Canceled)
            return EkipErrors.AlreadyCanceled;

        LifecycleStatus = EkipLifecycleStatus.Completed;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new EkipCompletedDomainEvent(Id, CreatorId, RecurringEkipId, CityId, utcNow));

        return Result.Success();
    }

    public Result IncrementApprovedMembers(int count = 1, DateTime? utcNow = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(count, 0);

        if (LifecycleStatus != EkipLifecycleStatus.Published)
            return EkipErrors.InvalidLifecycleTransition;

        if (MaxMembers.HasValue && ApprovedMembersCount + count > MaxMembers.Value)
            return EkipErrors.EkipIsFull;

        ApprovedMembersCount += count;
        if (MaxMembers.HasValue && ApprovedMembersCount >= MaxMembers.Value)
        {
            LifecycleStatus = EkipLifecycleStatus.Full;
        }

        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public Result DecrementApprovedMembers(int count = 1, DateTime? utcNow = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(count, 0);

        if (LifecycleStatus is EkipLifecycleStatus.Canceled or EkipLifecycleStatus.Completed)
            return EkipErrors.InvalidLifecycleTransition;

        if (ApprovedMembersCount <= 1)
            return Result.Success();

        ApprovedMembersCount = Math.Max(1, ApprovedMembersCount - count);

        if (LifecycleStatus == EkipLifecycleStatus.Full && (!MaxMembers.HasValue || ApprovedMembersCount < MaxMembers.Value))
        {
            LifecycleStatus = EkipLifecycleStatus.Published;
        }

        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public void CheckQuorum(DateTime utcNow)
    {
        if (utcNow < JoinDeadlineUtc || QuorumStatus != QuorumStatus.None)
            return;

        if (ApprovedMembersCount >= MinMembers)
        {
            QuorumStatus = QuorumStatus.ConfirmedToProceed;
        }
        else
        {
            QuorumStatus = QuorumStatus.PendingPoll;
            QuorumDecisionDeadlineUtc = EventDateTimeUtc.AddHours(-2);
        }

        UpdatedAtUtc = utcNow;
    }

    public Result ApproveModeration(DateTime utcNow)
    {
        if (ModerationStatus == EkipModerationStatus.Approved)
            return Result.Success();

        if (LifecycleStatus is EkipLifecycleStatus.Canceled or EkipLifecycleStatus.Completed)
            return EkipErrors.InvalidLifecycleTransition;

        ModerationStatus = EkipModerationStatus.Approved;
        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public Result RejectModeration(string reason, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return EkipErrors.CancellationReasonRequired;

        ModerationStatus = EkipModerationStatus.Rejected;
        UpdatedAtUtc = utcNow;

        if (LifecycleStatus is not (EkipLifecycleStatus.Canceled or EkipLifecycleStatus.Completed))
        {
            Cancel(reason, utcNow);
        }

        return Result.Success();
    }

    public void EscalateModerationToAdmin(DateTime utcNow)
    {
        ModerationStatus = EkipModerationStatus.EscalatedToAdmin;
        UpdatedAtUtc = utcNow;
    }

    public Result AttachRecurringPattern(Guid recurringEkipId, DateTime utcNow)
    {
        if (recurringEkipId == Guid.Empty)
            throw new ArgumentException("RecurringEkipId cannot be empty.", nameof(recurringEkipId));

        if (LifecycleStatus is EkipLifecycleStatus.Canceled or EkipLifecycleStatus.Completed)
            return EkipErrors.InvalidLifecycleTransition;

        RecurringEkipId = recurringEkipId;
        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public void IncrementViewsCount() => ViewsCount++;
}