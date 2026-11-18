using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Events.EkipApplication;
using Ekip.Domain.UnitTests.Helpers;
using EkipApplicationEntity = Ekip.Domain.Entities.EkipApplication.EkipApplication;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class EkipApplicationTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 14, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_GuardClauses_Should_Throw_On_Empty_Guids()
    {
        var id = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() =>
            EkipApplicationEntity.Create(Guid.Empty, id, id, EkipComposition.Solo, "Valid note", UtcNow));
        Assert.Throws<ArgumentException>(() =>
            EkipApplicationEntity.Create(id, Guid.Empty, id, EkipComposition.Solo, "Valid note", UtcNow));
        Assert.Throws<ArgumentException>(() =>
            EkipApplicationEntity.Create(id, id, Guid.Empty, EkipComposition.Solo, "Valid note", UtcNow));
    }

    [Fact]
    public void Create_Solo_Should_Accept_Exact_IntroNote_Bounds_And_Set_Status_Based_On_Capacity()
    {
        var minNoteApp = ResultAssert.Success(EkipApplicationEntity.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            EkipComposition.Solo,
            "  12345  ",
            UtcNow,
            isEkipCurrentlyFull: false));

        Assert.Equal("12345", minNoteApp.IntroNote);
        Assert.Equal(1, minNoteApp.PartySize);
        Assert.Equal(EkipApplicationStatus.PendingHostApproval, minNoteApp.ApplicationStatus);
        ResultAssert.HasDomainEvent<ApplicationSubmittedDomainEvent>(minNoteApp);
        Assert.DoesNotContain(minNoteApp.DomainEvents, e => e is ApplicationWaitlistedDomainEvent);

        var maxNoteFullApp = ResultAssert.Success(EkipApplicationEntity.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            EkipComposition.Solo,
            new string('a', 500),
            UtcNow,
            isEkipCurrentlyFull: true));

        Assert.Equal(EkipApplicationStatus.Waitlisted, maxNoteFullApp.ApplicationStatus);
        ResultAssert.HasDomainEvent<ApplicationSubmittedDomainEvent>(maxNoteFullApp);
        ResultAssert.HasDomainEvent<ApplicationWaitlistedDomainEvent>(maxNoteFullApp);
    }

    [Fact]
    public void Create_Should_Reject_Invalid_IntroNote_SelfCompanion_And_CompanionsCount_Mismatch()
    {
        var applicantId = Guid.CreateVersion7();

        ResultAssert.Failure(
            EkipApplicationEntity.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), applicantId, EkipComposition.Solo, "1234", UtcNow),
            EkipApplicationErrors.InvalidIntroNote);

        ResultAssert.Failure(
            EkipApplicationEntity.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), applicantId, EkipComposition.Solo, new string('x', 501), UtcNow),
            EkipApplicationErrors.InvalidIntroNote);

        ResultAssert.Failure(
            EkipApplicationEntity.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), applicantId, EkipComposition.Couple, "Valid intro", UtcNow, [applicantId]),
            EkipApplicationErrors.ApplicantCannotBeCompanion);

        ResultAssert.Failure(
            EkipApplicationEntity.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), applicantId, (EkipComposition)99, "Valid intro", UtcNow),
            EkipApplicationErrors.InvalidCompanionsCount);

        ResultAssert.Failure(
            EkipApplicationEntity.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), applicantId, EkipComposition.Solo, "Valid intro", UtcNow, [Guid.CreateVersion7()]),
            EkipApplicationErrors.InvalidCompanionsCount);

        ResultAssert.Failure(
            EkipApplicationEntity.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), applicantId, EkipComposition.Couple, "Valid intro", UtcNow, []),
            EkipApplicationErrors.InvalidCompanionsCount);

        ResultAssert.Failure(
            EkipApplicationEntity.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), applicantId, EkipComposition.Group, "Valid intro", UtcNow, [Guid.CreateVersion7()]),
            EkipApplicationErrors.InvalidCompanionsCount);
    }

    [Fact]
    public void RespondCompanion_Group_Should_Route_To_PendingHostApproval_Or_Waitlisted_When_All_Accept()
    {
        var c1 = Guid.CreateVersion7();
        var c2 = Guid.CreateVersion7();

        var app = ResultAssert.Success(EkipApplicationEntity.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            EkipComposition.Group,
            "Three friends ready for the boardgame night!",
            UtcNow,
            companionUserIds: [c1, c2]));

        Assert.Equal(3, app.PartySize);
        Assert.Equal(EkipApplicationStatus.WaitingCompanionApproval, app.ApplicationStatus);

        ResultAssert.Failure(app.Approve(UtcNow.AddMinutes(1)), EkipApplicationErrors.InvalidStatusTransition);
        ResultAssert.Failure(app.Reject("No", UtcNow.AddMinutes(1)), EkipApplicationErrors.InvalidStatusTransition);

        ResultAssert.Failure(
            app.RespondCompanion(Guid.CreateVersion7(), ApplicationCompanionStatus.Accepted, false, UtcNow.AddMinutes(2)),
            EkipApplicationErrors.CompanionNotFound);

        ResultAssert.Failure(
            app.RespondCompanion(c1, ApplicationCompanionStatus.Pending, false, UtcNow.AddMinutes(3)),
            EkipApplicationErrors.InvalidStatusTransition);

        ResultAssert.Success(app.RespondCompanion(c1, ApplicationCompanionStatus.Accepted, false, UtcNow.AddMinutes(5)));
        Assert.Equal(EkipApplicationStatus.WaitingCompanionApproval, app.ApplicationStatus);

        ResultAssert.Failure(
            app.RespondCompanion(c1, ApplicationCompanionStatus.Accepted, false, UtcNow.AddMinutes(6)),
            EkipApplicationErrors.CompanionAlreadyResponded);

        ResultAssert.Success(app.RespondCompanion(c2, ApplicationCompanionStatus.Accepted, isEkipCurrentlyFull: false, UtcNow.AddMinutes(10)));
        Assert.Equal(EkipApplicationStatus.PendingHostApproval, app.ApplicationStatus);
        ResultAssert.HasDomainEvent<ApplicationReadyForHostReviewDomainEvent>(app);

        ResultAssert.Failure(
            app.RespondCompanion(c2, ApplicationCompanionStatus.Accepted, false, UtcNow.AddMinutes(11)),
            EkipApplicationErrors.NotWaitingForCompanionApproval);

        ResultAssert.Success(app.Approve(UtcNow.AddMinutes(15)));
        Assert.Equal(EkipApplicationStatus.Approved, app.ApplicationStatus);
        var approvedEv = ResultAssert.HasDomainEvent<ApplicationApprovedDomainEvent>(app);
        Assert.Equal(3, approvedEv.PartySize);
        Assert.Equal(2, approvedEv.CompanionUserIds.Count);
    }

    [Fact]
    public void RespondCompanion_Couple_When_Ekip_Is_Full_Should_Route_To_Waitlisted()
    {
        var companionId = Guid.CreateVersion7();
        var app = ResultAssert.Success(EkipApplicationEntity.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            EkipComposition.Couple,
            "Joining as a couple!",
            UtcNow,
            companionUserIds: [companionId]));

        ResultAssert.Success(app.RespondCompanion(
            companionId,
            ApplicationCompanionStatus.Accepted,
            isEkipCurrentlyFull: true,
            UtcNow.AddMinutes(5)));

        Assert.Equal(EkipApplicationStatus.Waitlisted, app.ApplicationStatus);
        ResultAssert.HasDomainEvent<ApplicationWaitlistedDomainEvent>(app);
    }

    [Theory]
    [InlineData(ApplicationCompanionStatus.Declined)]
    [InlineData(ApplicationCompanionStatus.ReportedAsUnwanted)]
    public void RespondCompanion_Decline_Or_ReportUnwanted_Should_Invalidate_Application(ApplicationCompanionStatus status)
    {
        var companionId = Guid.CreateVersion7();
        var app = ResultAssert.Success(EkipApplicationEntity.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            EkipComposition.Couple,
            "Joining as a couple!",
            UtcNow,
            companionUserIds: [companionId]));

        ResultAssert.Success(app.RespondCompanion(companionId, status, false, UtcNow.AddMinutes(5)));

        Assert.Equal(EkipApplicationStatus.InvalidatedByCompanion, app.ApplicationStatus);
        var ev = ResultAssert.HasDomainEvent<ApplicationInvalidatedByCompanionDomainEvent>(app);
        Assert.Equal(companionId, ev.CompanionUserId);

        ResultAssert.Failure(app.Cancel(UtcNow.AddMinutes(10)), EkipApplicationErrors.CannotCancelProcessedApplication);
    }

    [Fact]
    public void PromoteFromWaitlist_Reject_And_Cancel_Should_Enforce_State_And_Reason_Length_Boundaries()
    {
        var waitlistedApp = ResultAssert.Success(EkipApplicationEntity.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            EkipComposition.Solo,
            "Waiting for a free spot.",
            UtcNow,
            isEkipCurrentlyFull: true));

        ResultAssert.Success(waitlistedApp.PromoteFromWaitlist(UtcNow.AddHours(1)));
        Assert.Equal(EkipApplicationStatus.PendingHostApproval, waitlistedApp.ApplicationStatus);
        ResultAssert.HasDomainEvent<ApplicationReadyForHostReviewDomainEvent>(waitlistedApp);

        ResultAssert.Failure(
            waitlistedApp.PromoteFromWaitlist(UtcNow.AddHours(2)),
            EkipApplicationErrors.InvalidStatusTransition);

        // Rejection reason > 500 chars fails
        ResultAssert.Failure(
            waitlistedApp.Reject(new string('r', 501), UtcNow.AddHours(2)),
            EkipApplicationErrors.InvalidRejectionReason);

        // Whitespace reason normalizes to null
        ResultAssert.Success(waitlistedApp.Reject("   ", UtcNow.AddHours(3)));
        Assert.Equal(EkipApplicationStatus.Rejected, waitlistedApp.ApplicationStatus);
        var rejectedEv = ResultAssert.HasDomainEvent<ApplicationRejectedDomainEvent>(waitlistedApp);
        Assert.Null(rejectedEv.Reason);

        ResultAssert.Failure(
            waitlistedApp.Cancel(UtcNow.AddHours(4)),
            EkipApplicationErrors.CannotCancelProcessedApplication);

        // Active PendingHostApproval application can be canceled by applicant once
        var cancelableApp = ResultAssert.Success(EkipApplicationEntity.Create(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), EkipComposition.Solo, "Can cancel me", UtcNow));
        ResultAssert.Success(cancelableApp.Cancel(UtcNow.AddMinutes(10)));
        Assert.Equal(EkipApplicationStatus.Canceled, cancelableApp.ApplicationStatus);
        ResultAssert.HasDomainEvent<ApplicationCanceledDomainEvent>(cancelableApp);
        ResultAssert.Failure(cancelableApp.Cancel(UtcNow.AddMinutes(15)), EkipApplicationErrors.CannotCancelProcessedApplication);
    }
}