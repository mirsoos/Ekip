using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Moderation;

public static class ModerationErrors
{
    public static readonly Error InvalidReportId = Error.Validation(
        "MODERATION.INVALID_REPORT_ID",
        "ReportId is required and cannot be empty.");

    public static readonly Error InvalidTargetId = Error.Validation(
        "MODERATION.INVALID_TARGET_ID",
        "TargetId is required and cannot be empty.");

    public static readonly Error InvalidTargetType = Error.Validation(
        "MODERATION.INVALID_TARGET_TYPE",
        "The specified report target type is invalid.");

    public static readonly Error InvalidReasonCategory = Error.Validation(
        "MODERATION.INVALID_REASON_CATEGORY",
        "The specified report reason category is invalid.");

    public static readonly Error CannotReportSelf = Error.Validation(
        "MODERATION.CANNOT_REPORT_SELF",
        "A user cannot submit an abuse report against their own profile.");

    public static readonly Error InvalidDescription = Error.Validation(
        "MODERATION.INVALID_DESCRIPTION",
        "Report description cannot exceed 2000 characters.");

    public static readonly Error TooManyEvidenceAssets = Error.Validation(
        "MODERATION.TOO_MANY_EVIDENCE_ASSETS",
        "An abuse report cannot attach more than 5 evidence media assets.");

    public static readonly Error InvalidEvidenceAssetId = Error.Validation(
        "MODERATION.INVALID_EVIDENCE_ASSET_ID",
        "Evidence MediaAssetId cannot be an empty GUID.");

    public static readonly Error InvalidAdminNote = Error.Validation(
        "MODERATION.INVALID_ADMIN_NOTE",
        "Admin resolution note is required and must be between 3 and 2000 characters.");

    public static readonly Error InvalidStatusTransition = Error.Conflict(
        "MODERATION.INVALID_STATUS_TRANSITION",
        "The requested status transition is invalid for the current abuse report state.");

    public static readonly Error ReportNotFound = Error.NotFound(
        "MODERATION.REPORT_NOT_FOUND",
        "The specified abuse report was not found.");
}