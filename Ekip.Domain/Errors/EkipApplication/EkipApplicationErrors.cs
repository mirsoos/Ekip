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
}