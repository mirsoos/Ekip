using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Events.Ekip;
using Ekip.Domain.Results;
using Ekip.Domain.UnitTests.Helpers;
using Ekip.Domain.ValueObjects.Ekip;
using EkipEntity = Ekip.Domain.Entities.Ekip.Ekip;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class EkipTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 14, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EventStart = UtcNow.AddDays(3);
    private static readonly DateTime JoinDeadline = UtcNow.AddDays(2);

    private static EkipEntity CreateValidSoloEkip(
        bool isDetailsPrivate = false,
        int minMembers = 2,
        int? maxMembers = 4)
    {
        var location = ResultAssert.Success(GeoLocation.Create(35.6892, 51.3890));
        var criteria = EkipJoinCriteria.CreateDefault();

        return ResultAssert.Success(EkipEntity.Create(
            idempotencyKey: Guid.CreateVersion7(),
            creatorId: Guid.CreateVersion7(),
            title: "  Boardgame Night  ",
            description: "Playing Catan and Ticket to Ride at the cafe.",
            category: EkipCategory.Entertainment,
            subCategory: "Boardgames",
            cityId: Guid.CreateVersion7(),
            exactLocationPoint: location,
            locationName: "Downtown Cafe",
            addressDetail: "Valiasr St, No 42",
            isDetailsPrivate: isDetailsPrivate,
            hostComposition: EkipComposition.Solo,
            minMembers: minMembers,
            maxMembers: maxMembers,
            eventDateTimeUtc: EventStart,
            durationHours: 3.5,
            joinDeadlineUtc: JoinDeadline,
            joinCriteria: criteria,
            utcNow: UtcNow,
            estimatedCost: 0m,
            tags: ["BoardGame", " boardgame ", "Cafe"]));
    }

    [Fact]
    public void Create_GuardClauses_Should_Throw_On_Empty_Guids_Or_Null_ValueObjects()
    {
        var id = Guid.CreateVersion7();
        var location = ResultAssert.Success(GeoLocation.Create(35.6892, 51.3890));
        var criteria = EkipJoinCriteria.CreateDefault();

        Assert.Throws<ArgumentException>(() => EkipEntity.Create(
            Guid.Empty, id, "Title", "Valid description here", EkipCategory.Entertainment, "Sub", id,
            location, "Loc", "Address 123", false, EkipComposition.Solo, 2, 4, EventStart, 2.0, JoinDeadline, criteria, UtcNow));

        Assert.Throws<ArgumentException>(() => EkipEntity.Create(
            id, Guid.Empty, "Title", "Valid description here", EkipCategory.Entertainment, "Sub", id,
            location, "Loc", "Address 123", false, EkipComposition.Solo, 2, 4, EventStart, 2.0, JoinDeadline, criteria, UtcNow));

        Assert.Throws<ArgumentException>(() => EkipEntity.Create(
            id, id, "Title", "Valid description here", EkipCategory.Entertainment, "Sub", Guid.Empty,
            location, "Loc", "Address 123", false, EkipComposition.Solo, 2, 4, EventStart, 2.0, JoinDeadline, criteria, UtcNow));

        Assert.Throws<ArgumentNullException>(() => EkipEntity.Create(
            id, id, "Title", "Valid description here", EkipCategory.Entertainment, "Sub", id,
            null!, "Loc", "Address 123", false, EkipComposition.Solo, 2, 4, EventStart, 2.0, JoinDeadline, criteria, UtcNow));

        Assert.Throws<ArgumentNullException>(() => EkipEntity.Create(
            id, id, "Title", "Valid description here", EkipCategory.Entertainment, "Sub", id,
            location, "Loc", "Address 123", false, EkipComposition.Solo, 2, 4, EventStart, 2.0, JoinDeadline, null!, UtcNow));
    }

    [Fact]
    public void Create_Solo_Should_Publish_Immediately_Normalize_Tags_And_Respect_Privacy_Jitter()
    {
        var publicEkip = CreateValidSoloEkip(isDetailsPrivate: false);

        Assert.Equal("Boardgame Night", publicEkip.Title);
        Assert.Equal(EkipLifecycleStatus.Published, publicEkip.LifecycleStatus);
        Assert.Equal(1, publicEkip.ApprovedMembersCount);
        Assert.Equal(EventStart.AddHours(3.5), publicEkip.EventEndDateTimeUtc);
        Assert.Equal(2, publicEkip.Tags.Count);
        Assert.Equal(publicEkip.ExactLocationPoint, publicEkip.PublicMapPoint);
        ResultAssert.HasDomainEvent<EkipCreatedDomainEvent>(publicEkip);
        ResultAssert.HasDomainEvent<EkipPublishedDomainEvent>(publicEkip);

        var privateEkip = CreateValidSoloEkip(isDetailsPrivate: true);
        var jitterDistance = privateEkip.ExactLocationPoint.DistanceInMetersTo(privateEkip.PublicMapPoint);
        Assert.InRange(jitterDistance, 295.0, 505.0);
    }

    [Fact]
    public void Create_Should_Validate_All_String_Numeric_Time_Enum_Tag_And_Media_Boundaries()
    {
        var creatorId = Guid.CreateVersion7();
        var cityId = Guid.CreateVersion7();
        var loc = ResultAssert.Success(GeoLocation.Create(35.6892, 51.3890));
        var crit = EkipJoinCriteria.CreateDefault();

        Result<EkipEntity> CallCreate(
            string title = "Cat",
            string desc = "1234567890",
            EkipCategory cat = EkipCategory.Entertainment,
            string sub = "AB",
            string locName = "CD",
            string addr = "12345",
            EkipComposition comp = EkipComposition.Solo,
            int minM = 2,
            int? maxM = 4,
            DateTime? evStart = null,
            double dur = 0.5,
            DateTime? deadline = null,
            decimal? cost = 0m,
            IEnumerable<Guid>? companions = null,
            IEnumerable<string>? tags = null,
            IEnumerable<Guid>? media = null) =>
            EkipEntity.Create(
                Guid.CreateVersion7(), creatorId, title, desc, cat, sub, cityId, loc, locName, addr, false,
                comp, minM, maxM, evStart ?? EventStart, dur, deadline ?? JoinDeadline, crit, UtcNow, cost,
                hostCompanionUserIds: companions, tags: tags, mediaAssetIds: media);

        // Exact lower/upper valid boundaries succeed
        ResultAssert.Success(CallCreate(
            title: new string('a', 100),
            desc: new string('b', 2000),
            sub: new string('c', 50),
            locName: new string('d', 100),
            addr: new string('e', 500),
            dur: 168.0,
            deadline: EventStart,
            tags: Enumerable.Range(1, 10).Select(i => $"tag_{i:00}"),
            media: Enumerable.Range(1, 5).Select(_ => Guid.CreateVersion7())));

        // String length failures
        ResultAssert.Failure(CallCreate(title: "ab"), EkipErrors.InvalidTitle);
        ResultAssert.Failure(CallCreate(title: new string('a', 101)), EkipErrors.InvalidTitle);
        ResultAssert.Failure(CallCreate(desc: "123456789"), EkipErrors.InvalidDescription);
        ResultAssert.Failure(CallCreate(desc: new string('b', 2001)), EkipErrors.InvalidDescription);
        ResultAssert.Failure(CallCreate(cat: (EkipCategory)99), EkipErrors.InvalidCategory);
        ResultAssert.Failure(CallCreate(sub: "a"), EkipErrors.InvalidSubCategory);
        ResultAssert.Failure(CallCreate(sub: new string('c', 51)), EkipErrors.InvalidSubCategory);
        ResultAssert.Failure(CallCreate(locName: "a"), EkipErrors.InvalidLocationName);
        ResultAssert.Failure(CallCreate(locName: new string('d', 101)), EkipErrors.InvalidLocationName);
        ResultAssert.Failure(CallCreate(addr: "1234"), EkipErrors.InvalidAddressDetail);
        ResultAssert.Failure(CallCreate(addr: new string('e', 501)), EkipErrors.InvalidAddressDetail);

        // Capacity, cost, time, duration, deadline failures
        ResultAssert.Failure(CallCreate(minM: 1), EkipErrors.InvalidMinMembers);
        ResultAssert.Failure(CallCreate(minM: 4, maxM: 3), EkipErrors.InvalidMaxMembers);
        ResultAssert.Failure(
            CallCreate(comp: EkipComposition.Group, minM: 2, maxM: 2, companions: [Guid.CreateVersion7(), Guid.CreateVersion7()]),
            EkipErrors.InvalidMaxMembers); // 1 host + 2 companions = 3 > maxMembers (2)
        ResultAssert.Failure(CallCreate(cost: -0.01m), EkipErrors.InvalidEstimatedCost);
        var pastEventResult = CallCreate(evStart: UtcNow, deadline: UtcNow);
        var pastEventValidation = Assert.IsType<ValidationError>(pastEventResult.Error);
        Assert.Contains(EkipErrors.EventMustBeInFuture, pastEventValidation.Errors);
        Assert.Contains(EkipErrors.InvalidJoinDeadline, pastEventValidation.Errors); ResultAssert.Failure(CallCreate(dur: 0.49), EkipErrors.InvalidDurationHours);
        ResultAssert.Failure(CallCreate(dur: 168.01), EkipErrors.InvalidDurationHours);
        ResultAssert.Failure(CallCreate(deadline: UtcNow), EkipErrors.InvalidJoinDeadline);
        ResultAssert.Failure(CallCreate(deadline: EventStart.AddMinutes(1)), EkipErrors.InvalidJoinDeadline);

        // Host composition & companions failures
        ResultAssert.Failure(CallCreate(comp: (EkipComposition)99), EkipErrors.InvalidHostComposition);
        ResultAssert.Failure(CallCreate(comp: EkipComposition.Couple, companions: [creatorId]), EkipErrors.HostCannotBeCompanion);
        ResultAssert.Failure(CallCreate(comp: EkipComposition.Solo, companions: [Guid.CreateVersion7()]), EkipErrors.InvalidHostCompanionsCount);
        ResultAssert.Failure(CallCreate(comp: EkipComposition.Couple, companions: []), EkipErrors.InvalidHostCompanionsCount);
        ResultAssert.Failure(CallCreate(comp: EkipComposition.Group, companions: [Guid.CreateVersion7()]), EkipErrors.InvalidHostCompanionsCount);

        // Tags & media failures
        ResultAssert.Failure(CallCreate(tags: ["a"]), EkipErrors.InvalidTag);
        ResultAssert.Failure(CallCreate(tags: [new string('t', 31)]), EkipErrors.InvalidTag);
        ResultAssert.Failure(CallCreate(tags: Enumerable.Range(1, 11).Select(i => $"tag_{i:00}")), EkipErrors.TooManyTags);
        ResultAssert.Failure(CallCreate(media: Enumerable.Range(1, 6).Select(_ => Guid.CreateVersion7())), EkipErrors.TooManyMediaAssets);
    }

    [Fact]
    public void RespondHostCompanion_Group_Should_Publish_Or_Mark_Full_When_All_Companions_Accept()
    {
        var companion1 = Guid.CreateVersion7();
        var companion2 = Guid.CreateVersion7();
        var location = ResultAssert.Success(GeoLocation.Create(35.6892, 51.3890));

        // MaxMembers = 3, Host (1) + 2 companions = 3 => should transition directly to Full when all accept
        var ekip = ResultAssert.Success(EkipEntity.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "Group Hiking",
            "Morning hike to Tochal peak with friends.",
            EkipCategory.Entertainment,
            "Hiking",
            Guid.CreateVersion7(),
            location,
            "Tochal",
            "Velenjak Telecabin Entrance",
            false,
            EkipComposition.Group,
            3,
            3,
            EventStart,
            5.0,
            JoinDeadline,
            EkipJoinCriteria.CreateDefault(),
            UtcNow,
            hostCompanionUserIds: [companion1, companion2]));

        Assert.Equal(EkipLifecycleStatus.WaitingHostCompanions, ekip.LifecycleStatus);

        ResultAssert.Failure(
            ekip.RespondHostCompanion(Guid.CreateVersion7(), HostCompanionStatus.Accepted, UtcNow.AddMinutes(1)),
            EkipErrors.HostCompanionNotFound);

        ResultAssert.Failure(
            ekip.RespondHostCompanion(companion1, HostCompanionStatus.Pending, UtcNow.AddMinutes(2)),
            EkipErrors.UnauthorizedCompanionAction);

        ResultAssert.Success(ekip.RespondHostCompanion(companion1, HostCompanionStatus.Accepted, UtcNow.AddMinutes(5)));
        Assert.Equal(2, ekip.ApprovedMembersCount);
        Assert.Equal(EkipLifecycleStatus.WaitingHostCompanions, ekip.LifecycleStatus);

        ResultAssert.Failure(
            ekip.RespondHostCompanion(companion1, HostCompanionStatus.Accepted, UtcNow.AddMinutes(6)),
            EkipErrors.HostCompanionAlreadyResponded);

        ResultAssert.Success(ekip.RespondHostCompanion(companion2, HostCompanionStatus.Accepted, UtcNow.AddMinutes(10)));
        Assert.Equal(3, ekip.ApprovedMembersCount);
        Assert.Equal(EkipLifecycleStatus.Full, ekip.LifecycleStatus);
        ResultAssert.HasDomainEvent<EkipPublishedDomainEvent>(ekip);
    }

    [Theory]
    [InlineData(HostCompanionStatus.Declined)]
    [InlineData(HostCompanionStatus.ReportedAsUnwanted)]
    public void RespondHostCompanion_Decline_Or_ReportUnwanted_Should_Cancel_Ekip(HostCompanionStatus negativeResponse)
    {
        var companionId = Guid.CreateVersion7();
        var location = ResultAssert.Success(GeoLocation.Create(35.6892, 51.3890));

        var ekip = ResultAssert.Success(EkipEntity.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "Couple Dinner",
            "Double date Italian dinner night.",
            EkipCategory.Entertainment,
            "Dining",
            Guid.CreateVersion7(),
            location,
            "Bella Restaurant",
            "Jordan St, Alley 4",
            false,
            EkipComposition.Couple,
            2,
            4,
            EventStart,
            2.5,
            JoinDeadline,
            EkipJoinCriteria.CreateDefault(),
            UtcNow,
            hostCompanionUserIds: [companionId]));

        ResultAssert.Success(ekip.RespondHostCompanion(companionId, negativeResponse, UtcNow.AddMinutes(10)));

        Assert.Equal(EkipLifecycleStatus.Canceled, ekip.LifecycleStatus);
        ResultAssert.HasDomainEvent<EkipCanceledDomainEvent>(ekip);

        // Cannot respond after ekip is Canceled
        ResultAssert.Failure(
            ekip.RespondHostCompanion(companionId, HostCompanionStatus.Accepted, UtcNow.AddMinutes(15)),
            EkipErrors.InvalidLifecycleTransition);
    }

    [Fact]
    public void Increment_And_Decrement_ApprovedMembers_Should_Enforce_Positive_Count_And_Lifecycle_Guards()
    {
        var ekip = CreateValidSoloEkip(minMembers: 2, maxMembers: 3);

        Assert.Throws<ArgumentOutOfRangeException>(() => ekip.IncrementApprovedMembers(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ekip.IncrementApprovedMembers(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ekip.DecrementApprovedMembers(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ekip.DecrementApprovedMembers(-2));

        // Exceeding MaxMembers (1 + 3 > 3) fails with EkipIsFull
        ResultAssert.Failure(ekip.IncrementApprovedMembers(3, UtcNow.AddHours(1)), EkipErrors.EkipIsFull);

        // Reaching MaxMembers (1 + 2 == 3) transitions to Full
        ResultAssert.Success(ekip.IncrementApprovedMembers(2, UtcNow.AddHours(1)));
        Assert.Equal(3, ekip.ApprovedMembersCount);
        Assert.Equal(EkipLifecycleStatus.Full, ekip.LifecycleStatus);

        // Member leaves => re-opens to Published
        ResultAssert.Success(ekip.DecrementApprovedMembers(1, UtcNow.AddHours(2)));
        Assert.Equal(2, ekip.ApprovedMembersCount);
        Assert.Equal(EkipLifecycleStatus.Published, ekip.LifecycleStatus);

        // Floor at 1 (Host)
        ResultAssert.Success(ekip.DecrementApprovedMembers(5, UtcNow.AddHours(3)));
        Assert.Equal(1, ekip.ApprovedMembersCount);

        // Complete ekip => DecrementApprovedMembers is rejected
        ResultAssert.Success(ekip.Complete(EventStart.AddHours(4)));
        ResultAssert.Failure(ekip.DecrementApprovedMembers(1, EventStart.AddHours(5)), EkipErrors.InvalidLifecycleTransition);
    }

    [Fact]
    public void Cancel_And_Complete_Should_Enforce_Terminal_States_And_LateCancellation_Boundary()
    {
        var earlyEkip = CreateValidSoloEkip();
        ResultAssert.Failure(earlyEkip.Cancel("   ", UtcNow.AddHours(1)), EkipErrors.CancellationReasonRequired);

        ResultAssert.Success(earlyEkip.Cancel("Weather issue", JoinDeadline.AddTicks(-1)));
        var earlyEv = ResultAssert.HasDomainEvent<EkipCanceledDomainEvent>(earlyEkip);
        Assert.False(earlyEv.IsLateCancellation);
        ResultAssert.Failure(earlyEkip.Complete(EventStart), EkipErrors.AlreadyCanceled);

        var lateEkip = CreateValidSoloEkip();
        ResultAssert.Success(lateEkip.Cancel("Emergency", JoinDeadline));
        var lateEv = ResultAssert.HasDomainEvent<EkipCanceledDomainEvent>(lateEkip);
        Assert.True(lateEv.IsLateCancellation);

        var completedEkip = CreateValidSoloEkip();
        ResultAssert.Success(completedEkip.Complete(EventStart.AddHours(4)));
        ResultAssert.HasDomainEvent<EkipCompletedDomainEvent>(completedEkip);
        ResultAssert.Failure(completedEkip.Complete(EventStart.AddHours(5)), EkipErrors.AlreadyCompleted);
        ResultAssert.Failure(completedEkip.Cancel("Too late", EventStart.AddHours(5)), EkipErrors.CannotCancelCompletedEkip);
    }

    [Fact]
    public void CheckQuorum_Moderation_AttachRecurring_And_ViewsCount_Should_Work_Correctly()
    {
        // Quorum ConfirmedToProceed when ApprovedMembersCount >= MinMembers
        var confirmedEkip = CreateValidSoloEkip(minMembers: 2, maxMembers: 4);
        ResultAssert.Success(confirmedEkip.IncrementApprovedMembers(1, UtcNow.AddHours(1)));
        confirmedEkip.CheckQuorum(JoinDeadline);
        Assert.Equal(QuorumStatus.ConfirmedToProceed, confirmedEkip.QuorumStatus);

        // Quorum PendingPoll when ApprovedMembersCount < MinMembers
        var pollEkip = CreateValidSoloEkip(minMembers: 3, maxMembers: 5);
        pollEkip.CheckQuorum(JoinDeadline.AddTicks(-1)); // Before deadline => no-op
        Assert.Equal(QuorumStatus.None, pollEkip.QuorumStatus);

        pollEkip.CheckQuorum(JoinDeadline);
        Assert.Equal(QuorumStatus.PendingPoll, pollEkip.QuorumStatus);
        Assert.Equal(EventStart.AddHours(-2), pollEkip.QuorumDecisionDeadlineUtc);

        // Moderation & Recurring pattern & Views
        pollEkip.EscalateModerationToAdmin(UtcNow.AddMinutes(5));
        Assert.Equal(EkipModerationStatus.EscalatedToAdmin, pollEkip.ModerationStatus);

        ResultAssert.Success(pollEkip.ApproveModeration(UtcNow.AddMinutes(10)));
        Assert.Equal(EkipModerationStatus.Approved, pollEkip.ModerationStatus);

        Assert.Throws<ArgumentException>(() => pollEkip.AttachRecurringPattern(Guid.Empty, UtcNow));
        var recurringId = Guid.CreateVersion7();
        ResultAssert.Success(pollEkip.AttachRecurringPattern(recurringId, UtcNow.AddMinutes(15)));
        Assert.Equal(recurringId, pollEkip.RecurringEkipId);

        pollEkip.IncrementViewsCount();
        Assert.Equal(1, pollEkip.ViewsCount);

        ResultAssert.Failure(pollEkip.RejectModeration("", UtcNow.AddMinutes(20)), EkipErrors.CancellationReasonRequired);
        ResultAssert.Success(pollEkip.RejectModeration("Policy violation", UtcNow.AddMinutes(20)));
        Assert.Equal(EkipModerationStatus.Rejected, pollEkip.ModerationStatus);
        Assert.Equal(EkipLifecycleStatus.Canceled, pollEkip.LifecycleStatus);
    }
}