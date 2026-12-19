using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Gamification;

public static class GamificationErrors
{
    public static readonly Error InvalidEventType = Error.Validation(
        "GAMIFICATION.INVALID_EVENT_TYPE",
        "Reputation event type is invalid.");

    public static readonly Error InvalidReputationDelta = Error.Validation(
        "GAMIFICATION.INVALID_REPUTATION_DELTA",
        "At least one of XP delta or Honor delta must be non-zero.");

    public static readonly Error SelfActorNotAllowed = Error.Validation(
        "GAMIFICATION.SELF_ACTOR_NOT_ALLOWED",
        "A user cannot trigger a peer reputation event for themselves.");

    public static readonly Error InvalidRatingScore = Error.Validation(
        "GAMIFICATION.INVALID_RATING_SCORE",
        "Rating score must be between 1 and 5.");

    public static readonly Error InvalidDescription = Error.Validation(
        "GAMIFICATION.INVALID_DESCRIPTION",
        "Description cannot exceed 500 characters.");

    public static readonly Error InvalidReferenceEntityType = Error.Validation(
        "GAMIFICATION.INVALID_REFERENCE_ENTITY_TYPE",
        "Reference entity type cannot exceed 100 characters.");

    public static readonly Error InvalidBalance = Error.Validation(
        "GAMIFICATION.INVALID_BALANCE",
        "XP balance after transaction cannot be negative.");

    public static readonly Error ManualAdjustmentRequiresExplicitDeltas = Error.Validation(
        "GAMIFICATION.MANUAL_ADJUSTMENT_REQUIRES_EXPLICIT_DELTAS",
        "Admin manual reputation adjustments require explicit XP or Honor deltas.");

    public static readonly Error InvalidPageSize = Error.Validation(
        "GAMIFICATION.INVALID_PAGE_SIZE",
        "PageSize must be between 1 and 100.");

    public static readonly Error InvalidCursor = Error.Validation(
        "GAMIFICATION.INVALID_CURSOR",
        "Pagination cursor format is invalid.");

    public static readonly Error InvalidBadgeId = Error.Validation(
        "GAMIFICATION.INVALID_BADGE_ID",
        "Badge ID is invalid.");

    public static readonly Error BadgeNotFound = Error.NotFound(
        "GAMIFICATION.BADGE_NOT_FOUND",
        "The requested badge was not found.");

    public static readonly Error InvalidMissionId = Error.Validation(
        "GAMIFICATION.INVALID_MISSION_ID",
        "Mission ID is required and cannot be empty.");

    public static readonly Error MissionNotFound = Error.NotFound(
        "GAMIFICATION.MISSION_NOT_FOUND",
        "The requested mission was not found.");

    public static readonly Error MissionInactive = Error.Conflict(
        "GAMIFICATION.MISSION_INACTIVE",
        "This mission is no longer active.");

    public static readonly Error MissionNotCompleted = Error.Conflict(
        "GAMIFICATION.MISSION_NOT_COMPLETED",
        "Mission target has not been reached yet.");

    public static readonly Error MissionAlreadyClaimed = Error.Conflict(
        "GAMIFICATION.MISSION_ALREADY_CLAIMED",
        "Mission reward has already been claimed for this period.");

    public static readonly Error InvalidCode = Error.Validation(
        "GAMIFICATION.INVALID_CODE",
        "Code is required and cannot exceed 100 characters.");

    public static readonly Error InvalidTitle = Error.Validation(
        "GAMIFICATION.INVALID_TITLE",
        "Title is required and cannot exceed 150 characters.");

    public static readonly Error InvalidMissionTarget = Error.Validation(
        "GAMIFICATION.INVALID_MISSION_TARGET",
        "Mission target count must be greater than zero.");

    public static readonly Error InvalidBadgeThreshold = Error.Validation(
        "GAMIFICATION.INVALID_BADGE_THRESHOLD",
        "Badge threshold must be greater than zero for automatic conditions.");

    public static readonly Error InvalidMissionReward = Error.Validation(
        "GAMIFICATION.INVALID_MISSION_REWARD",
        "Mission XP and Honor rewards cannot be negative.");

    public static readonly Error InvalidPeriodKey = Error.Validation(
        "GAMIFICATION.INVALID_PERIOD_KEY",
        "Mission period key is invalid or expired for claiming.");
}