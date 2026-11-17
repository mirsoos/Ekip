using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Review;

public static class ReviewErrors
{
    public static readonly Error SelfReviewNotAllowed = Error.Validation(
        "REVIEW.SELF_REVIEW_NOT_ALLOWED",
        "A user cannot submit a review for themselves.");

    public static readonly Error InvalidScore = Error.Validation(
        "REVIEW.INVALID_SCORE",
        "Review score must be between 1 and 5.");

    public static readonly Error InvalidComment = Error.Validation(
        "REVIEW.INVALID_COMMENT",
        "Review comment cannot exceed 1000 characters.");

    public static readonly Error InvalidToxicityScore = Error.Validation(
        "REVIEW.INVALID_TOXICITY_SCORE",
        "Toxicity score must be between 0 and 1.");

    public static readonly Error InvalidModerationTransition = Error.Conflict(
        "REVIEW.INVALID_MODERATION_TRANSITION",
        "This moderation transition is not allowed for the current review status.");

    public static readonly Error InvalidIdempotencyKey = Error.Validation(
        "REVIEW.INVALID_IDEMPOTENCY_KEY",
        "IdempotencyKey is required and cannot be empty.");

    public static readonly Error InvalidReviewId = Error.Validation(
        "REVIEW.INVALID_REVIEW_ID",
        "ReviewId is required and cannot be empty.");

    public static readonly Error InvalidTargetUserId = Error.Validation(
        "REVIEW.INVALID_TARGET_USER_ID",
        "TargetUserId is required and cannot be empty.");

    public static readonly Error InvalidAuthorUserId = Error.Validation(
        "REVIEW.INVALID_AUTHOR_USER_ID",
        "AuthorUserId is required and cannot be empty.");

    public static readonly Error InvalidEkipId = Error.Validation(
        "REVIEW.INVALID_EKIP_ID",
        "EkipId is required and cannot be empty.");

    public static readonly Error ReviewNotFound = Error.NotFound(
        "REVIEW.NOT_FOUND",
        "The specified profile review was not found.");

    public static readonly Error ReviewAlreadyExists = Error.Conflict(
        "REVIEW.ALREADY_EXISTS",
        "You have already submitted a review for this user in this ekip.");

    public static readonly Error AuthorNotCheckedIn = Error.Forbidden(
        "REVIEW.AUTHOR_NOT_CHECKED_IN",
        "Only members who physically checked in via GPS to this ekip can submit a review.");

    public static readonly Error TargetNotCheckedIn = Error.Conflict(
        "REVIEW.TARGET_NOT_CHECKED_IN",
        "You can only review members who physically checked in to this ekip.");

    public static readonly Error SubmissionInProgress = Error.Conflict(
        "REVIEW.SUBMISSION_IN_PROGRESS",
        "Another review submission request is currently in progress.");

    public static readonly Error UnauthorizedReviewAction = Error.Forbidden(
        "REVIEW.UNAUTHORIZED_ACTION",
        "Only the original author can modify this profile review.");
}