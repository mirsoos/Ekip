using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.EkipApplication;

public static class EkipApplicationErrors
{
    public static readonly Error InvalidIntroNote = Error.Validation(
        "APPLICATION.INVALID_INTRO_NOTE",
        "Introduction note must be between 5 and 500 characters.");

    public static readonly Error ApplicantCannotBeCompanion = Error.Validation(
        "APPLICATION.APPLICANT_CANNOT_BE_COMPANION",
        "The applicant user cannot invite themselves as a companion.");

    public static readonly Error InvalidCompanionsCount = Error.Validation(
        "APPLICATION.INVALID_COMPANIONS_COUNT",
        "Application companions count does not match the chosen join type (Solo = 0, Couple = 1, Group >= 2).");

    public static readonly Error CompanionNotFound = Error.NotFound(
        "APPLICATION.COMPANION_NOT_FOUND",
        "The specified application companion was not found.");

    public static readonly Error CompanionAlreadyResponded = Error.Conflict(
        "APPLICATION.COMPANION_ALREADY_RESPONDED",
        "The companion has already responded to this join invitation.");

    public static readonly Error NotWaitingForCompanionApproval = Error.Conflict(
        "APPLICATION.NOT_WAITING_FOR_COMPANION",
        "This application is not currently waiting for companion approvals.");

    public static readonly Error InvalidStatusTransition = Error.Conflict(
        "APPLICATION.INVALID_STATUS_TRANSITION",
        "The requested status transition is invalid for the current application state.");

    public static readonly Error AlreadyApproved = Error.Conflict(
        "APPLICATION.ALREADY_APPROVED",
        "This application has already been approved.");

    public static readonly Error AlreadyRejected = Error.Conflict(
        "APPLICATION.ALREADY_REJECTED",
        "This application has already been rejected.");

    public static readonly Error AlreadyCanceled = Error.Conflict(
        "APPLICATION.ALREADY_CANCELED",
        "This application has already been canceled.");

    public static readonly Error CannotCancelProcessedApplication = Error.Conflict(
        "APPLICATION.CANNOT_CANCEL_PROCESSED",
        "Cannot cancel an application that has already been approved, rejected, or invalidated.");

    public static readonly Error HostCannotApplyToOwnEkip = Error.Conflict(
        "APPLICATION.HOST_CANNOT_APPLY_TO_OWN_EKIP",
        "The host creator cannot apply to their own ekip.");

    public static readonly Error AlreadyActiveMember = Error.Conflict(
        "APPLICATION.ALREADY_ACTIVE_MEMBER",
        "You are already an active member of this ekip.");

    public static readonly Error AlreadyHasActiveApplication = Error.Conflict(
        "APPLICATION.ALREADY_HAS_ACTIVE_APPLICATION",
        "You already have a pending or approved active application for this ekip.");

    public static readonly Error EkipNotAcceptingApplications = Error.Conflict(
        "APPLICATION.EKIP_NOT_ACCEPTING_APPLICATIONS",
        "This ekip is not currently open for new applications.");

    public static readonly Error JoinDeadlinePassed = Error.Validation(
        "APPLICATION.JOIN_DEADLINE_PASSED",
        "The deadline for joining this ekip has already passed.");

    public static readonly Error CriteriaGenderMismatch = Error.Validation(
        "APPLICATION.CRITERIA_GENDER_MISMATCH",
        "Your gender does not match the target gender criteria for this ekip.");

    public static readonly Error CriteriaJoinTypeNotAllowed = Error.Validation(
        "APPLICATION.CRITERIA_JOIN_TYPE_NOT_ALLOWED",
        "The chosen join type composition is not allowed by this ekip's criteria.");

    public static readonly Error CriteriaUnderMinAge = Error.Validation(
        "APPLICATION.CRITERIA_UNDER_MIN_AGE",
        "You do not meet the minimum age requirement for this ekip.");

    public static readonly Error CriteriaOverMaxAge = Error.Validation(
        "APPLICATION.CRITERIA_OVER_MAX_AGE",
        "You exceed the maximum age limit for this ekip.");

    public static readonly Error CriteriaLevelTooLow = Error.Validation(
        "APPLICATION.CRITERIA_LEVEL_TOO_LOW",
        "Your gamification level is lower than the required minimum level.");

    public static readonly Error CriteriaScoreTooLow = Error.Validation(
        "APPLICATION.CRITERIA_SCORE_TOO_LOW",
        "Your public rating score is lower than the required minimum score.");

    public static readonly Error CriteriaHonorTooLow = Error.Validation(
        "APPLICATION.CRITERIA_HONOR_TOO_LOW",
        "Your honor trust score is lower than the required minimum honor.");

    public static readonly Error CriteriaPremiumRequired = Error.Forbidden(
        "APPLICATION.CRITERIA_PREMIUM_REQUIRED",
        "This ekip is exclusive to premium subscribed members.");

    public static readonly Error ApplicationNotFound = Error.NotFound(
        "APPLICATION.NOT_FOUND",
        "The specified ekip application was not found.");

    public static readonly Error UnauthorizedHostAction = Error.Forbidden(
        "APPLICATION.UNAUTHORIZED_HOST_ACTION",
        "Only the host creator can approve or reject applications for this ekip.");

    public static readonly Error CannotApproveCapacityExceeded = Error.Conflict(
        "APPLICATION.CAPACITY_EXCEEDED",
        "Approving this party size would exceed the maximum capacity of the ekip.");

    public static readonly Error InvalidIdempotencyKey = Error.Validation(
        "APPLICATION.INVALID_IDEMPOTENCY_KEY",
        "IdempotencyKey is required and cannot be empty.");

    public static readonly Error InvalidApplicationId = Error.Validation(
        "APPLICATION.INVALID_APPLICATION_ID",
        "ApplicationId is required and cannot be empty.");

    public static readonly Error InvalidEkipId = Error.Validation(
        "APPLICATION.INVALID_EKIP_ID",
        "EkipId is required and cannot be empty.");

    public static readonly Error InvalidApplicantId = Error.Validation(
        "APPLICATION.INVALID_APPLICANT_ID",
        "ApplicantId is required and cannot be empty.");

    public static readonly Error InvalidHostUserId = Error.Validation(
        "APPLICATION.INVALID_HOST_USER_ID",
        "HostUserId is required and cannot be empty.");

    public static readonly Error InvalidCompanionId = Error.Validation(
        "APPLICATION.INVALID_COMPANION_ID",
        "CompanionUserId cannot be an empty GUID.");

    public static readonly Error InvalidRejectionReason = Error.Validation(
        "APPLICATION.INVALID_REJECTION_REASON",
        "Rejection reason cannot exceed 500 characters.");

    public static readonly Error UnauthorizedApplicantAction = Error.Forbidden(
        "APPLICATION.UNAUTHORIZED_APPLICANT_ACTION",
        "Only the applicant who submitted this application can cancel it.");
}