using Ekip.Domain.Entities.AI;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Events.Ekip;
using Ekip.Domain.UnitTests.Helpers;
using Ekip.Domain.ValueObjects.Ekip;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class EkipMemberAndRecurringTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 14, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime JoinDeadline = UtcNow.AddDays(1);
    private static readonly DateTime EventStart = UtcNow.AddDays(2);
    private static readonly DateTime EventEnd = EventStart.AddHours(3);

    [Fact]
    public void EkipMember_Factories_Should_Throw_On_Empty_Guids()
    {
        var id = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() => EkipMember.CreateHost(Guid.Empty, id, UtcNow));
        Assert.Throws<ArgumentException>(() => EkipMember.CreateHost(id, Guid.Empty, UtcNow));

        Assert.Throws<ArgumentException>(() => EkipMember.CreateHostCompanion(Guid.Empty, id, UtcNow));
        Assert.Throws<ArgumentException>(() => EkipMember.CreateHostCompanion(id, Guid.Empty, UtcNow));

        Assert.Throws<ArgumentException>(() => EkipMember.CreateParticipant(Guid.Empty, id, id, UtcNow));
        Assert.Throws<ArgumentException>(() => EkipMember.CreateParticipant(id, Guid.Empty, id, UtcNow));
        Assert.Throws<ArgumentException>(() => EkipMember.CreateParticipant(id, id, Guid.Empty, UtcNow));
    }

    [Fact]
    public void EkipMember_CheckIn_Should_Enforce_Exact_TimeWindow_Distance_And_Status_Guards()
    {
        var venueLocation = ResultAssert.Success(GeoLocation.Create(35.6892, 51.3890));
        var nearbyLocation = ResultAssert.Success(GeoLocation.Create(35.6895, 51.3890)); // ~33m away
        var farLocation = ResultAssert.Success(GeoLocation.Create(35.7050, 51.3890));    // ~1.75km away

        var member = ResultAssert.Success(EkipMember.CreateParticipant(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), UtcNow));

        Assert.Throws<ArgumentNullException>(() =>
            member.CheckIn(null!, venueLocation, EventStart, EventEnd, EventStart));
        Assert.Throws<ArgumentNullException>(() =>
            member.CheckIn(nearbyLocation, null!, EventStart, EventEnd, EventStart));

        // 1 tick before EventStart => fails
        ResultAssert.Failure(
            member.CheckIn(nearbyLocation, venueLocation, EventStart, EventEnd, EventStart.AddTicks(-1)),
            EkipErrors.CheckInTimeWindowInvalid);

        // 1 tick after EventEnd => fails
        ResultAssert.Failure(
            member.CheckIn(nearbyLocation, venueLocation, EventStart, EventEnd, EventEnd.AddTicks(1)),
            EkipErrors.CheckInTimeWindowInvalid);

        // Distance > 500m => fails
        ResultAssert.Failure(
            member.CheckIn(farLocation, venueLocation, EventStart, EventEnd, EventStart),
            EkipErrors.CheckInLocationOutOfRange);

        // Exact EventStart boundary => succeeds
        ResultAssert.Success(member.CheckIn(nearbyLocation, venueLocation, EventStart, EventEnd, EventStart));
        Assert.Equal(AttendanceStatus.CheckedIn, member.AttendanceStatus);
        Assert.Equal(EventStart, member.CheckInAtUtc);
        ResultAssert.HasDomainEvent<MemberCheckedInDomainEvent>(member);

        // Duplicate CheckIn => fails
        ResultAssert.Failure(
            member.CheckIn(nearbyLocation, venueLocation, EventStart, EventEnd, EventEnd),
            EkipErrors.MemberAlreadyCheckedIn);

        // Exact EventEnd boundary on a second member => succeeds
        var secondMember = ResultAssert.Success(EkipMember.CreateParticipant(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), UtcNow));
        ResultAssert.Success(secondMember.CheckIn(nearbyLocation, venueLocation, EventStart, EventEnd, EventEnd));
    }

    [Fact]
    public void EkipMember_Leave_And_Kick_Should_Protect_Host_Validate_Reason_And_Check_Exact_Deadline_Boundary()
    {
        var ekipId = Guid.CreateVersion7();
        var host = ResultAssert.Success(EkipMember.CreateHost(ekipId, Guid.CreateVersion7(), UtcNow));

        ResultAssert.Failure(host.Leave(JoinDeadline, UtcNow.AddHours(1)), EkipErrors.HostCannotLeave);
        ResultAssert.Failure(host.Kick(Guid.CreateVersion7(), "Rule violation", UtcNow.AddHours(1)), EkipErrors.HostCannotBeKicked);

        // 1 tick before JoinDeadline => IsLateLeave = false
        var earlyParticipant = ResultAssert.Success(EkipMember.CreateParticipant(
            ekipId, Guid.CreateVersion7(), Guid.CreateVersion7(), UtcNow));
        ResultAssert.Success(earlyParticipant.Leave(JoinDeadline, JoinDeadline.AddTicks(-1)));
        Assert.Equal(EkipMembershipStatus.Left, earlyParticipant.MembershipStatus);
        var earlyEv = ResultAssert.HasDomainEvent<MemberLeftDomainEvent>(earlyParticipant);
        Assert.False(earlyEv.IsLateLeave);

        // Exact JoinDeadline => IsLateLeave = true
        var lateParticipant = ResultAssert.Success(EkipMember.CreateParticipant(
            ekipId, Guid.CreateVersion7(), Guid.CreateVersion7(), UtcNow));
        ResultAssert.Success(lateParticipant.Leave(JoinDeadline, JoinDeadline));
        var lateEv = ResultAssert.HasDomainEvent<MemberLeftDomainEvent>(lateParticipant);
        Assert.True(lateEv.IsLateLeave);

        // Kick guards & active participant kick
        var kickedParticipant = ResultAssert.Success(EkipMember.CreateParticipant(
            ekipId, Guid.CreateVersion7(), Guid.CreateVersion7(), UtcNow));
        var hostUserId = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() => kickedParticipant.Kick(Guid.Empty, "Reason", UtcNow));
        ResultAssert.Failure(kickedParticipant.Kick(hostUserId, null!, UtcNow), EkipErrors.KickReasonRequired);
        ResultAssert.Failure(kickedParticipant.Kick(hostUserId, "   ", UtcNow), EkipErrors.KickReasonRequired);

        ResultAssert.Success(kickedParticipant.Kick(hostUserId, "  Disruptive behavior  ", UtcNow.AddHours(2)));
        Assert.Equal(EkipMembershipStatus.Kicked, kickedParticipant.MembershipStatus);
        var kickEv = ResultAssert.HasDomainEvent<MemberKickedDomainEvent>(kickedParticipant);
        Assert.Equal("Disruptive behavior", kickEv.Reason);

        // Inactive member cannot CheckIn, Leave, Kick, or be reported NoShow
        var loc = ResultAssert.Success(GeoLocation.Create(35.6892, 51.3890));
        ResultAssert.Failure(kickedParticipant.CheckIn(loc, loc, EventStart, EventEnd, EventStart), EkipErrors.MemberNotActive);
        ResultAssert.Failure(kickedParticipant.Leave(JoinDeadline, UtcNow.AddHours(3)), EkipErrors.MemberNotActive);
        ResultAssert.Failure(kickedParticipant.Kick(hostUserId, "Again", UtcNow.AddHours(3)), EkipErrors.MemberNotActive);
        ResultAssert.Failure(kickedParticipant.ReportNoShow(EventStart, EventStart), EkipErrors.MemberNotActive);
    }

    [Fact]
    public void EkipMember_ReportNoShow_Should_Transition_At_Threshold_Block_CheckIn_And_Emit_Event_Once()
    {
        var member = ResultAssert.Success(EkipMember.CreateHostCompanion(
            Guid.CreateVersion7(), Guid.CreateVersion7(), UtcNow));

        // 1 tick before EventStart => fails
        ResultAssert.Failure(
            member.ReportNoShow(EventStart, EventStart.AddTicks(-1)),
            EkipErrors.EventNotStartedForNoShowReport);

        // Exact EventStart => 1st report succeeds
        ResultAssert.Success(member.ReportNoShow(EventStart, EventStart, reportThreshold: 2));
        Assert.Equal(1, member.NoShowReportedCount);
        Assert.Equal(AttendanceStatus.Registered, member.AttendanceStatus);
        Assert.Empty(member.DomainEvents);

        // 2nd report => transitions to NoShow and emits event
        ResultAssert.Success(member.ReportNoShow(EventStart, EventStart.AddMinutes(15), reportThreshold: 2));
        Assert.Equal(2, member.NoShowReportedCount);
        Assert.Equal(AttendanceStatus.NoShow, member.AttendanceStatus);
        var ev = ResultAssert.HasDomainEvent<MemberMarkedNoShowDomainEvent>(member);
        Assert.Equal(2, ev.TotalReports);

        // Member marked as NoShow cannot CheckIn afterwards
        var loc = ResultAssert.Success(GeoLocation.Create(35.6892, 51.3890));
        ResultAssert.Failure(
            member.CheckIn(loc, loc, EventStart, EventEnd, EventStart.AddMinutes(20)),
            EkipErrors.MemberMarkedAsNoShow);

        // 3rd report increments counter without duplicate event
        member.ClearDomainEvents();
        ResultAssert.Success(member.ReportNoShow(EventStart, EventStart.AddMinutes(30), reportThreshold: 2));
        Assert.Equal(3, member.NoShowReportedCount);
        Assert.Empty(member.DomainEvents);
    }

    [Theory]
    [InlineData(RecurrenceFrequency.Daily, 1)]
    [InlineData(RecurrenceFrequency.Weekly, 7)]
    [InlineData(RecurrenceFrequency.BiWeekly, 14)]
    public void RecurringEkip_SpawnNextOccurrence_Should_Calculate_Frequencies_And_Deactivate_With_Event_At_MaxOccurrences(
        RecurrenceFrequency frequency,
        int expectedDaysAdded)
    {
        var recurring = ResultAssert.Success(RecurringEkip.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            frequency,
            joinDeadlineOffsetHours: 1,
            initialEventDateTimeUtc: EventStart,
            utcNow: UtcNow,
            maxOccurrences: 2));

        var nextDate = ResultAssert.Success(recurring.SpawnNextOccurrence(EventStart.AddHours(3)));

        Assert.Equal(EventStart.AddDays(expectedDaysAdded), nextDate);
        Assert.Equal(2, recurring.OccurrencesCount);
        Assert.False(recurring.IsActive);

        ResultAssert.HasDomainEvent<RecurringEkipOccurrenceSpawnedDomainEvent>(recurring);
        ResultAssert.HasDomainEvent<RecurringEkipDeactivatedDomainEvent>(recurring);

        ResultAssert.Failure(recurring.SpawnNextOccurrence(nextDate.AddHours(3)), EkipErrors.RecurringPatternInactive);
        ResultAssert.Failure(recurring.Activate(nextDate.AddHours(4)), EkipErrors.RecurringPatternInactive);
    }

    [Fact]
    public void RecurringEkip_Create_Monthly_And_Validation_Boundaries_Should_Be_Enforced()
    {
        var id = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() =>
            RecurringEkip.Create(Guid.Empty, id, RecurrenceFrequency.Weekly, 24, EventStart, UtcNow));
        Assert.Throws<ArgumentException>(() =>
            RecurringEkip.Create(id, Guid.Empty, RecurrenceFrequency.Weekly, 24, EventStart, UtcNow));

        ResultAssert.Failure(
            RecurringEkip.Create(id, id, (RecurrenceFrequency)99, 24, EventStart, UtcNow),
            EkipErrors.InvalidRecurrenceFrequency);

        ResultAssert.Failure(
            RecurringEkip.Create(id, id, RecurrenceFrequency.Weekly, 0, EventStart, UtcNow),
            EkipErrors.InvalidJoinDeadlineOffset);

        ResultAssert.Failure(
            RecurringEkip.Create(id, id, RecurrenceFrequency.Weekly, 169, EventStart, UtcNow),
            EkipErrors.InvalidJoinDeadlineOffset);

        ResultAssert.Failure(
            RecurringEkip.Create(id, id, RecurrenceFrequency.Weekly, 168, EventStart, UtcNow, maxOccurrences: 1),
            EkipErrors.InvalidMaxOccurrences);

        ResultAssert.Failure(
            RecurringEkip.Create(id, id, RecurrenceFrequency.Weekly, 168, EventStart, UtcNow, endsAtUtc: EventStart),
            EkipErrors.InvalidRecurrenceEndDate);

        // Monthly pattern with EndsAtUtc
        var monthly = ResultAssert.Success(RecurringEkip.Create(
            id, id, RecurrenceFrequency.Monthly, 168, EventStart, UtcNow, endsAtUtc: EventStart.AddMonths(1)));

        // First spawn equals EndsAtUtc exactly => succeeds
        var firstNext = ResultAssert.Success(monthly.SpawnNextOccurrence(EventStart.AddHours(2)));
        Assert.Equal(EventStart.AddMonths(1), firstNext);
        Assert.True(monthly.IsActive);

        // Second spawn exceeds EndsAtUtc => deactivates and fails
        ResultAssert.Failure(monthly.SpawnNextOccurrence(firstNext.AddHours(2)), EkipErrors.RecurringPatternInactive);
        Assert.False(monthly.IsActive);
        ResultAssert.HasDomainEvent<RecurringEkipDeactivatedDomainEvent>(monthly);

        // Cannot re-activate after EndsAtUtc has passed
        ResultAssert.Failure(monthly.Activate(firstNext), EkipErrors.RecurringPatternInactive);
    }

    [Fact]
    public void EkipSemanticVector_Should_Validate_Dimensions_Reject_NonFinite_Values_And_Clone_Array()
    {
        var ekipId = Guid.CreateVersion7();
        var cityId = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() =>
            EkipSemanticVector.Create(Guid.Empty, cityId, new float[EkipSemanticVector.VectorDimensions], UtcNow));
        Assert.Throws<ArgumentException>(() =>
            EkipSemanticVector.Create(ekipId, Guid.Empty, new float[EkipSemanticVector.VectorDimensions], UtcNow));

        ResultAssert.Failure(
            EkipSemanticVector.Create(ekipId, cityId, null!, UtcNow),
            EkipErrors.InvalidEmbeddingVector);

        ResultAssert.Failure(
            EkipSemanticVector.Create(ekipId, cityId, new float[512], UtcNow),
            EkipErrors.InvalidEmbeddingVector);

        var nanVector = new float[EkipSemanticVector.VectorDimensions];
        nanVector[10] = float.NaN;
        ResultAssert.Failure(
            EkipSemanticVector.Create(ekipId, cityId, nanVector, UtcNow),
            EkipErrors.InvalidEmbeddingVector);

        var infVector = new float[EkipSemanticVector.VectorDimensions];
        infVector[0] = float.PositiveInfinity;
        ResultAssert.Failure(
            EkipSemanticVector.Create(ekipId, cityId, infVector, UtcNow),
            EkipErrors.InvalidEmbeddingVector);

        // Defensive clone on Create
        var validVector = new float[EkipSemanticVector.VectorDimensions];
        validVector[0] = 0.75f;
        var vectorEntity = ResultAssert.Success(EkipSemanticVector.Create(ekipId, cityId, validVector, UtcNow));
        validVector[0] = 999.0f;
        Assert.Equal(0.75f, vectorEntity.ContentVector[0]);

        // Defensive clone and NaN validation on UpdateVector
        ResultAssert.Failure(vectorEntity.UpdateVector(nanVector, UtcNow.AddMinutes(1)), EkipErrors.InvalidEmbeddingVector);

        var updatedArray = new float[EkipSemanticVector.VectorDimensions];
        updatedArray[0] = 0.25f;
        ResultAssert.Success(vectorEntity.UpdateVector(updatedArray, UtcNow.AddMinutes(2)));
        updatedArray[0] = -100.0f;
        Assert.Equal(0.25f, vectorEntity.ContentVector[0]);

        // UpdateCity guard & success
        Assert.Throws<ArgumentException>(() => vectorEntity.UpdateCity(Guid.Empty, UtcNow));
        var newCityId = Guid.CreateVersion7();
        vectorEntity.UpdateCity(newCityId, UtcNow.AddMinutes(5));
        Assert.Equal(newCityId, vectorEntity.CityId);
    }
}