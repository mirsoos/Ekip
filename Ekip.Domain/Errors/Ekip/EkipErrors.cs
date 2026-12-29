using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Ekip;

public static class EkipErrors
{
    public static readonly Error InvalidJoinTypes = Error.Validation(
        "EKIP.INVALID_JOIN_TYPES",
        "At least one valid join composition type (Solo, Couple, or Group) must be allowed.");

    public static readonly Error InvalidTargetGender = Error.Validation(
        "EKIP.INVALID_TARGET_GENDER",
        "The specified target gender filter is invalid.");

    public static readonly Error InvalidAgeRange = Error.Validation(
        "EKIP.INVALID_AGE_RANGE",
        "Age limits must be between 18 and 120, and minimum age cannot exceed maximum age.");

    public static readonly Error InvalidLevelCriteria = Error.Validation(
        "EKIP.INVALID_LEVEL_CRITERIA",
        "Minimum level criterion must be greater than or equal to 1.");

    public static readonly Error InvalidScoreCriteria = Error.Validation(
        "EKIP.INVALID_SCORE_CRITERIA",
        "Minimum public score criterion must be between 1.00 and 5.00.");

    public static readonly Error InvalidTitle = Error.Validation(
        "EKIP.INVALID_TITLE",
        "Ekip title must be between 3 and 100 characters.");

    public static readonly Error InvalidDescription = Error.Validation(
        "EKIP.INVALID_DESCRIPTION",
        "Ekip description must be between 10 and 2000 characters.");

    public static readonly Error InvalidSubCategory = Error.Validation(
        "EKIP.INVALID_SUBCATEGORY",
        "Sub-category must be between 2 and 50 characters.");

    public static readonly Error InvalidLocationName = Error.Validation(
        "EKIP.INVALID_LOCATION_NAME",
        "Location name must be between 2 and 100 characters.");

    public static readonly Error InvalidAddressDetail = Error.Validation(
        "EKIP.INVALID_ADDRESS_DETAIL",
        "Address detail must be between 5 and 500 characters.");

    public static readonly Error InvalidMinMembers = Error.Validation(
        "EKIP.INVALID_MIN_MEMBERS",
        "Minimum members capacity must be at least 2.");

    public static readonly Error InvalidMaxMembers = Error.Validation(
        "EKIP.INVALID_MAX_MEMBERS",
        "Maximum members capacity cannot be less than minimum members capacity.");

    public static readonly Error InvalidEstimatedCost = Error.Validation(
        "EKIP.INVALID_ESTIMATED_COST",
        "Estimated cost per member cannot be negative.");

    public static readonly Error EventMustBeInFuture = Error.Validation(
        "EKIP.EVENT_MUST_BE_IN_FUTURE",
        "Event date and time must be set in the future.");

    public static readonly Error InvalidJoinDeadline = Error.Validation(
        "EKIP.INVALID_JOIN_DEADLINE",
        "Join deadline must be in the future and cannot be after the event start time.");

    public static readonly Error HostCannotBeCompanion = Error.Validation(
        "EKIP.HOST_CANNOT_BE_COMPANION",
        "The host creator cannot invite themselves as a companion.");

    public static readonly Error InvalidHostCompanionsCount = Error.Validation(
        "EKIP.INVALID_HOST_COMPANIONS_COUNT",
        "Host companions count does not match the chosen host composition (Solo = 0, Couple = 1, Group >= 2).");

    public static readonly Error DuplicateHostCompanion = Error.Conflict(
        "EKIP.DUPLICATE_HOST_COMPANION",
        "A companion user cannot be invited more than once to the same ekip.");

    public static readonly Error HostCompanionNotFound = Error.NotFound(
        "EKIP.HOST_COMPANION_NOT_FOUND",
        "The specified host companion was not found in this ekip.");

    public static readonly Error HostCompanionAlreadyResponded = Error.Conflict(
        "EKIP.HOST_COMPANION_ALREADY_RESPONDED",
        "The host companion has already responded to this invitation.");

    public static readonly Error UnauthorizedCompanionAction = Error.Forbidden(
        "EKIP.UNAUTHORIZED_COMPANION_ACTION",
        "Only the invited companion user can respond to this companion invitation.");

    public static readonly Error TooManyTags = Error.Validation(
        "EKIP.TOO_MANY_TAGS",
        "An ekip cannot have more than 10 tags.");

    public static readonly Error InvalidTag = Error.Validation(
        "EKIP.INVALID_TAG",
        "Each tag must be between 2 and 30 characters.");

    public static readonly Error TooManyMediaAssets = Error.Validation(
        "EKIP.TOO_MANY_MEDIA_ASSETS",
        "An ekip cannot attach more than 5 media assets.");

    public static readonly Error AlreadyCanceled = Error.Conflict(
        "EKIP.ALREADY_CANCELED",
        "The ekip has already been canceled.");

    public static readonly Error AlreadyCompleted = Error.Conflict(
        "EKIP.ALREADY_COMPLETED",
        "The ekip has already been completed.");

    public static readonly Error CannotCancelCompletedEkip = Error.Conflict(
        "EKIP.CANNOT_CANCEL_COMPLETED",
        "Cannot cancel an ekip that has already been completed.");

    public static readonly Error CancellationReasonRequired = Error.Validation(
        "EKIP.CANCELLATION_REASON_REQUIRED",
        "A cancellation reason must be provided when canceling an ekip.");

    public static readonly Error InvalidLifecycleTransition = Error.Conflict(
        "EKIP.INVALID_LIFECYCLE_TRANSITION",
        "The requested lifecycle status transition is invalid for the current state.");

    public static readonly Error EkipIsFull = Error.Conflict(
        "EKIP.IS_FULL",
        "The ekip has already reached its maximum approved member capacity.");

    public static readonly Error MemberNotActive = Error.Conflict(
        "EKIP.MEMBER_NOT_ACTIVE",
        "The member is not in an active membership state.");

    public static readonly Error MemberAlreadyCheckedIn = Error.Conflict(
        "EKIP.MEMBER_ALREADY_CHECKED_IN",
        "The member has already checked in via GPS.");

    public static readonly Error MemberMarkedAsNoShow = Error.Conflict(
        "EKIP.MEMBER_MARKED_AS_NO_SHOW",
        "The member has already been recorded as a no-show.");

    public static readonly Error CheckInLocationOutOfRange = Error.Validation(
        "EKIP.CHECK_IN_LOCATION_OUT_OF_RANGE",
        "Your current GPS location is too far from the ekip meetup venue.");

    public static readonly Error CheckInTimeWindowInvalid = Error.Validation(
        "EKIP.CHECK_IN_TIME_WINDOW_INVALID",
        "GPS check-in is only allowed during the active event time window.");

    public static readonly Error HostCannotLeave = Error.Conflict(
        "EKIP.HOST_CANNOT_LEAVE",
        "The host creator cannot leave their own ekip; the ekip must be canceled instead.");

    public static readonly Error HostCannotBeKicked = Error.Conflict(
        "EKIP.HOST_CANNOT_BE_KICKED",
        "The host creator cannot be kicked from the ekip.");

    public static readonly Error KickReasonRequired = Error.Validation(
        "EKIP.KICK_REASON_REQUIRED",
        "A reason must be provided when kicking a member from the ekip.");

    public static readonly Error CannotReportCheckedInMemberAsNoShow = Error.Conflict(
        "EKIP.CANNOT_REPORT_CHECKED_IN_MEMBER",
        "Cannot report a member as no-show who has already verified physical presence via GPS.");

    public static readonly Error EventNotStartedForNoShowReport = Error.Validation(
        "EKIP.EVENT_NOT_STARTED_FOR_NO_SHOW",
        "No-show reports can only be submitted after the event start time.");

    public static readonly Error InvalidRecurrenceFrequency = Error.Validation(
        "EKIP.INVALID_RECURRENCE_FREQUENCY",
        "The specified recurrence frequency is invalid.");

    public static readonly Error InvalidJoinDeadlineOffset = Error.Validation(
        "EKIP.INVALID_JOIN_DEADLINE_OFFSET",
        "Join deadline offset hours must be at least 1 hour and cannot exceed 168 hours (7 days).");

    public static readonly Error InvalidMaxOccurrences = Error.Validation(
        "EKIP.INVALID_MAX_OCCURRENCES",
        "Maximum occurrences for a recurring pattern must be at least 2.");

    public static readonly Error InvalidRecurrenceEndDate = Error.Validation(
        "EKIP.INVALID_RECURRENCE_END_DATE",
        "Recurrence end date must be strictly after the first scheduled event date.");

    public static readonly Error RecurringPatternInactive = Error.Conflict(
        "EKIP.RECURRING_PATTERN_INACTIVE",
        "The recurring pattern is inactive or has reached its maximum occurrences limit.");

    public static readonly Error InvalidEmbeddingVector = Error.Validation(
        "EKIP.INVALID_EMBEDDING_VECTOR",
        "Content embedding vector must contain exactly 1536 finite dimensions.");

    public static readonly Error MaxActiveEkipsLimitReached = Error.Conflict(
        "EKIP.MAX_ACTIVE_LIMIT_REACHED",
        "You have reached the maximum allowed active ekips limit for your subscription tier.");

    public static readonly Error CityNotFound = Error.NotFound(
        "EKIP.CITY_NOT_FOUND",
        "The specified city does not exist or is currently inactive.");

    public static readonly Error CreationInProgress = Error.Conflict(
        "EKIP.CREATION_IN_PROGRESS",
        "Another ekip creation request is currently being processed for this idempotency key.");

    public static readonly Error EkipNotFound = Error.NotFound(
        "EKIP.NOT_FOUND",
        "The specified ekip was not found.");

    public static readonly Error InvalidDurationHours = Error.Validation(
        "EKIP.INVALID_DURATION_HOURS",
        "Event duration must be between 0.5 hours (30 minutes) and 168 hours (7 days).");

    public static readonly Error InvalidIdempotencyKey = Error.Validation(
        "EKIP.INVALID_IDEMPOTENCY_KEY",
        "IdempotencyKey is required and cannot be empty.");

    public static readonly Error InvalidEkipId = Error.Validation(
        "EKIP.INVALID_EKIP_ID",
        "EkipId is required and cannot be empty.");

    public static readonly Error InvalidCreatorId = Error.Validation(
        "EKIP.INVALID_CREATOR_ID",
        "CreatorId is required and cannot be empty.");

    public static readonly Error InvalidCityId = Error.Validation(
        "EKIP.INVALID_CITY_ID",
        "CityId is required and cannot be empty.");

    public static readonly Error InvalidUserId = Error.Validation(
        "EKIP.INVALID_USER_ID",
        "UserId is required and cannot be empty.");

    public static readonly Error InvalidCompanionId = Error.Validation(
        "EKIP.INVALID_COMPANION_ID",
        "CompanionUserId cannot be an empty GUID.");

    public static readonly Error InvalidMediaAssetId = Error.Validation(
        "EKIP.INVALID_MEDIA_ASSET_ID",
        "MediaAssetId cannot be an empty GUID.");

    public static readonly Error InvalidRecurringEkipId = Error.Validation(
        "EKIP.INVALID_RECURRING_EKIP_ID",
        "RecurringEkipId cannot be an empty GUID when provided.");

    public static readonly Error InvalidSponsoredPlaceId = Error.Validation(
        "EKIP.INVALID_SPONSORED_PLACE_ID",
        "SponsoredPlaceId cannot be an empty GUID when provided.");

    public static readonly Error InvalidCategory = Error.Validation(
        "EKIP.INVALID_CATEGORY",
        "The specified ekip category is invalid.");

    public static readonly Error InvalidHostComposition = Error.Validation(
        "EKIP.INVALID_HOST_COMPOSITION",
        "The specified host composition is invalid.");

    public static readonly Error InvalidCursor = Error.Validation(
        "EKIP.INVALID_CURSOR",
        "Pagination cursor format is invalid.");

    public static readonly Error InvalidPageSize = Error.Validation(
        "EKIP.INVALID_PAGE_SIZE",
        "PageSize must be between 1 and 50.");

    public static readonly Error InvalidSearchRadius = Error.Validation(
        "EKIP.INVALID_SEARCH_RADIUS",
        "Search radius must be between 100 meters and 100,000 meters (100 km).");

    public static readonly Error InvalidSpatialQuery = Error.Validation(
        "EKIP.INVALID_SPATIAL_QUERY",
        "ViewerLatitude, ViewerLongitude, and RadiusMeters must all be provided together for spatial search.");

    public static readonly Error InvalidMemberRole = Error.Validation(
        "EKIP.INVALID_MEMBER_ROLE",
        "The specified ekip member role filter is invalid.");

    public static readonly Error InvalidLifecycleStatus = Error.Validation(
        "EKIP.INVALID_LIFECYCLE_STATUS",
        "The specified ekip lifecycle status filter is invalid.");

    public static readonly Error UnauthorizedHostAction = Error.Forbidden(
        "EKIP.UNAUTHORIZED_HOST_ACTION",
        "Only the host creator can perform this action on the ekip.");

    public static readonly Error MemberNotFound = Error.NotFound(
        "EKIP.MEMBER_NOT_FOUND",
        "The specified ekip member was not found.");
}