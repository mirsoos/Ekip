using Ekip.Domain.Base;
using Ekip.Domain.Enums.Moderation;
using Ekip.Domain.Errors.Moderation;
using Ekip.Domain.Events.Moderation;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Moderation;

public class AbuseReport : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public const int MaxDescriptionLength = 2000;
    public const int MaxAdminNoteLength = 2000;
    public const int MaxEvidenceAssetsCount = 5;

    public Guid IdempotencyKey { get; private set; }
    public Guid ReporterId { get; private set; }
    public Guid TargetId { get; private set; }
    public ReportReasonCategory Reason { get; private set; }
    public ReportTargetType TargetType { get; private set; }
    public AbuseReportStatus Status { get; private set; } = AbuseReportStatus.Submitted;
    public string? AdminNote { get; private set; }
    public Guid? ResolvedByAdminId { get; private set; }
    public DateTime? ResolvedAtUtc { get; private set; }
    public string? Description { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private readonly List<Guid> _evidenceMediaAssetIds = [];
    public IReadOnlyCollection<Guid> EvidenceMediaAssetIds => _evidenceMediaAssetIds.AsReadOnly();

    private AbuseReport() { }

    private AbuseReport(
        Guid idempotencyKey,
        Guid reporterId,
        Guid targetId,
        ReportTargetType targetType,
        ReportReasonCategory reason,
        string? description,
        DateTime createdAtUtc)
    {
        IdempotencyKey = idempotencyKey;
        ReporterId = reporterId;
        TargetId = targetId;
        TargetType = targetType;
        Reason = reason;
        Status = AbuseReportStatus.Submitted;
        Description = description;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<AbuseReport> Submit(
        Guid idempotencyKey,
        Guid reporterId,
        Guid targetId,
        ReportTargetType targetType,
        ReportReasonCategory reason,
        DateTime utcNow,
        string? description = null,
        IEnumerable<Guid>? evidenceMediaAssetIds = null)
    {
        if (idempotencyKey == Guid.Empty) throw new ArgumentException("IdempotencyKey cannot be empty.", nameof(idempotencyKey));
        if (reporterId == Guid.Empty) throw new ArgumentException("ReporterId cannot be empty.", nameof(reporterId));
        if (targetId == Guid.Empty) throw new ArgumentException("TargetId cannot be empty.", nameof(targetId));

        List<Error>? errors = null;

        if (!Enum.IsDefined(targetType))
        {
            errors ??= [];
            errors.Add(ModerationErrors.InvalidTargetType);
        }

        if (!Enum.IsDefined(reason))
        {
            errors ??= [];
            errors.Add(ModerationErrors.InvalidReasonCategory);
        }

        if (targetType == ReportTargetType.UserProfile && reporterId == targetId)
        {
            errors ??= [];
            errors.Add(ModerationErrors.CannotReportSelf);
        }

        var normalizedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (normalizedDescription is { Length: > MaxDescriptionLength })
        {
            errors ??= [];
            errors.Add(ModerationErrors.InvalidDescription);
        }

        var rawEvidence = evidenceMediaAssetIds?.Distinct().ToList() ?? [];
        if (rawEvidence.Any(id => id == Guid.Empty))
        {
            errors ??= [];
            errors.Add(ModerationErrors.InvalidEvidenceAssetId);
        }
        else if (rawEvidence.Count > MaxEvidenceAssetsCount)
        {
            errors ??= [];
            errors.Add(ModerationErrors.TooManyEvidenceAssets);
        }

        if (errors is not null)
        {
            return errors.Count == 1 ? errors[0] : new ValidationError(errors);
        }

        var report = new AbuseReport(
            idempotencyKey,
            reporterId,
            targetId,
            targetType,
            reason,
            normalizedDescription,
            utcNow);

        report._evidenceMediaAssetIds.AddRange(rawEvidence);

        report.AddDomainEvent(new AbuseReportSubmittedDomainEvent(
            report.Id,
            report.ReporterId,
            report.TargetId,
            report.TargetType,
            report.Reason,
            utcNow));

        return report;
    }

    public Result MarkUnderReview(Guid adminId, DateTime utcNow)
    {
        if (adminId == Guid.Empty)
            throw new ArgumentException("AdminId cannot be empty.", nameof(adminId));

        if (Status != AbuseReportStatus.Submitted)
            return ModerationErrors.InvalidStatusTransition;

        Status = AbuseReportStatus.UnderReview;
        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public Result Resolve(Guid adminId, bool penalizeTarget, string adminNote, DateTime utcNow)
    {
        if (adminId == Guid.Empty)
            throw new ArgumentException("AdminId cannot be empty.", nameof(adminId));

        if (Status is not (AbuseReportStatus.Submitted or AbuseReportStatus.UnderReview))
            return ModerationErrors.InvalidStatusTransition;

        var normalizedNote = adminNote?.Trim() ?? string.Empty;
        if (normalizedNote.Length is < 3 or > MaxAdminNoteLength)
            return ModerationErrors.InvalidAdminNote;

        Status = penalizeTarget
            ? AbuseReportStatus.ResolvedPenalized
            : AbuseReportStatus.Dismissed;

        AdminNote = normalizedNote;
        ResolvedByAdminId = adminId;
        ResolvedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new AbuseReportResolvedDomainEvent(
            Id,
            ReporterId,
            TargetId,
            TargetType,
            Status,
            adminId,
            utcNow));

        return Result.Success();
    }
}