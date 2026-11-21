using Ekip.Domain.Entities.Moderation;
using Ekip.Domain.Enums.Moderation;
using Ekip.Domain.Errors.Moderation;
using Ekip.Domain.Events.Moderation;
using Ekip.Domain.UnitTests.Helpers;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class AbuseReportTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 14, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Submit_GuardClauses_And_Validation_Should_Enforce_All_Invariants()
    {
        var id = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() =>
            AbuseReport.Submit(Guid.Empty, id, id, ReportTargetType.Ekip, ReportReasonCategory.Spam, UtcNow));
        Assert.Throws<ArgumentException>(() =>
            AbuseReport.Submit(id, Guid.Empty, id, ReportTargetType.Ekip, ReportReasonCategory.Spam, UtcNow));
        Assert.Throws<ArgumentException>(() =>
            AbuseReport.Submit(id, id, Guid.Empty, ReportTargetType.Ekip, ReportReasonCategory.Spam, UtcNow));

        // Self-report on UserProfile is rejected
        ResultAssert.Failure(
            AbuseReport.Submit(Guid.CreateVersion7(), id, id, ReportTargetType.UserProfile, ReportReasonCategory.FakeProfile, UtcNow),
            ModerationErrors.CannotReportSelf);

        ResultAssert.Failure(
            AbuseReport.Submit(Guid.CreateVersion7(), id, Guid.CreateVersion7(), (ReportTargetType)99, ReportReasonCategory.Spam, UtcNow),
            ModerationErrors.InvalidTargetType);

        ResultAssert.Failure(
            AbuseReport.Submit(Guid.CreateVersion7(), id, Guid.CreateVersion7(), ReportTargetType.Ekip, (ReportReasonCategory)99, UtcNow),
            ModerationErrors.InvalidReasonCategory);

        ResultAssert.Failure(
            AbuseReport.Submit(
                Guid.CreateVersion7(), id, Guid.CreateVersion7(), ReportTargetType.Ekip, ReportReasonCategory.Spam, UtcNow,
                description: new string('d', AbuseReport.MaxDescriptionLength + 1)),
            ModerationErrors.InvalidDescription);

        ResultAssert.Failure(
            AbuseReport.Submit(
                Guid.CreateVersion7(), id, Guid.CreateVersion7(), ReportTargetType.Ekip, ReportReasonCategory.Spam, UtcNow,
                evidenceMediaAssetIds: [Guid.Empty]),
            ModerationErrors.InvalidEvidenceAssetId);

        ResultAssert.Failure(
            AbuseReport.Submit(
                Guid.CreateVersion7(), id, Guid.CreateVersion7(), ReportTargetType.Ekip, ReportReasonCategory.Spam, UtcNow,
                evidenceMediaAssetIds: Enumerable.Range(1, 6).Select(_ => Guid.CreateVersion7())),
            ModerationErrors.TooManyEvidenceAssets);
    }

    [Fact]
    public void Submit_MarkUnderReview_And_Resolve_Should_Transition_State_And_Emit_Events()
    {
        var asset1 = Guid.CreateVersion7();
        var report = ResultAssert.Success(AbuseReport.Submit(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            ReportTargetType.ChatMessage,
            ReportReasonCategory.Harassment,
            UtcNow,
            description: "  Offensive message in chat  ",
            evidenceMediaAssetIds: [asset1, asset1]));

        Assert.Equal(AbuseReportStatus.Submitted, report.Status);
        Assert.Equal("Offensive message in chat", report.Description);
        Assert.Single(report.EvidenceMediaAssetIds);
        ResultAssert.HasDomainEvent<AbuseReportSubmittedDomainEvent>(report);

        var adminId = Guid.CreateVersion7();
        Assert.Throws<ArgumentException>(() => report.MarkUnderReview(Guid.Empty, UtcNow));

        ResultAssert.Success(report.MarkUnderReview(adminId, UtcNow.AddMinutes(10)));
        Assert.Equal(AbuseReportStatus.UnderReview, report.Status);

        // Cannot MarkUnderReview twice
        ResultAssert.Failure(report.MarkUnderReview(adminId, UtcNow.AddMinutes(11)), ModerationErrors.InvalidStatusTransition);

        // Resolve validation & success
        Assert.Throws<ArgumentException>(() => report.Resolve(Guid.Empty, true, "Valid note", UtcNow));
        ResultAssert.Failure(report.Resolve(adminId, true, "ab", UtcNow), ModerationErrors.InvalidAdminNote);

        var resolveTime = UtcNow.AddMinutes(20);
        ResultAssert.Success(report.Resolve(adminId, penalizeTarget: true, "  User suspended for 3 days  ", resolveTime));

        Assert.Equal(AbuseReportStatus.ResolvedPenalized, report.Status);
        Assert.Equal("User suspended for 3 days", report.AdminNote);
        Assert.Equal(adminId, report.ResolvedByAdminId);
        Assert.Equal(resolveTime, report.ResolvedAtUtc);

        var resolvedEv = ResultAssert.HasDomainEvent<AbuseReportResolvedDomainEvent>(report);
        Assert.Equal(AbuseReportStatus.ResolvedPenalized, resolvedEv.ResolutionStatus);

        // Cannot resolve an already resolved report
        ResultAssert.Failure(report.Resolve(adminId, false, "Try again", resolveTime.AddMinutes(5)), ModerationErrors.InvalidStatusTransition);
    }
}