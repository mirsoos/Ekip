using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Media;

public static class MediaErrors
{
    public static readonly Error InvalidUsageContext = Error.Validation(
        "MEDIA.INVALID_USAGE_CONTEXT",
        "Media usage context is invalid.");

    public static readonly Error InvalidStorageKey = Error.Validation(
        "MEDIA.INVALID_STORAGE_KEY",
        "Storage key is required and cannot exceed 500 characters.");

    public static readonly Error InvalidNsfwProbability = Error.Validation(
        "MEDIA.INVALID_NSFW_PROBABILITY",
        "NSFW probability must be between 0 and 1.");

    public static readonly Error InvalidErrorMessage = Error.Validation(
        "MEDIA.INVALID_ERROR_MESSAGE",
        "Scan error message cannot be empty or exceed 1000 characters.");

    public static readonly Error InvalidModerationTransition = Error.Conflict(
        "MEDIA.INVALID_MODERATION_TRANSITION",
        "This moderation transition is not allowed for the current media status.");

    public static readonly Error NotFound = Error.NotFound(
        "MEDIA.NOT_FOUND",
        "Media asset was not found.");

    public static readonly Error AccessDenied = Error.Forbidden(
        "MEDIA.ACCESS_DENIED",
        "You do not have permission to access this media asset.");

    public static readonly Error ModerationNotApplicable = Error.Conflict(
        "MEDIA.MODERATION_NOT_APPLICABLE",
        "Moderation is not applicable to this media usage context.");

    public static readonly Error InvalidContentType = Error.Validation(
        "MEDIA.INVALID_CONTENT_TYPE",
        "File content type is missing or not allowed for this usage context.");

    public static readonly Error InvalidFileSize = Error.Validation(
        "MEDIA.INVALID_FILE_SIZE",
        "File size must be positive and within the allowed limit.");

    public static readonly Error InvalidFileName = Error.Validation(
        "MEDIA.INVALID_FILE_NAME",
        "File name is invalid or exceeds the allowed length.");

    public static readonly Error UploadTicketNotFoundOrExpired = Error.NotFound(
        "MEDIA.UPLOAD_TICKET_NOT_FOUND_OR_EXPIRED",
        "Media upload session was not found or has expired.");

    public static readonly Error FileNotUploaded = Error.Validation(
        "MEDIA.FILE_NOT_UPLOADED",
        "Uploaded file was not found in object storage.");

    public static readonly Error UploadedFileMismatch = Error.Validation(
        "MEDIA.UPLOADED_FILE_MISMATCH",
        "Uploaded file metadata does not match the authorized upload request.");

    public static readonly Error StorageKeyAlreadyRegistered = Error.Conflict(
        "MEDIA.STORAGE_KEY_ALREADY_REGISTERED",
        "This media storage key has already been registered.");

    public static readonly Error UploadInProgress = Error.Conflict(
        "MEDIA.UPLOAD_IN_PROGRESS",
        "Media upload completion is already in progress.");

    public static readonly Error ModerationInProgress = Error.Conflict(
        "MEDIA.MODERATION_IN_PROGRESS",
        "Media moderation is already in progress.");

    public static readonly Error NotReadyForRead = Error.Conflict(
        "MEDIA.NOT_READY_FOR_READ",
        "Media asset is not available for reading in its current status.");

    public static readonly Error InvalidPageSize = Error.Validation(
        "MEDIA.INVALID_PAGE_SIZE",
        "Page size must be within the allowed range.");

    public static readonly Error InvalidCursor = Error.Validation(
        "MEDIA.INVALID_CURSOR",
        "Pagination cursor is invalid.");

    public static readonly Error StorageUnavailable = Error.Failure(
        "MEDIA.STORAGE_UNAVAILABLE",
        "Object storage service is currently unavailable.");

    public static readonly Error InvalidMediaAssetId = Error.Validation(
        "MEDIA.INVALID_MEDIA_ASSET_ID",
        "Media asset identifier cannot be empty.");

    public static readonly Error InvalidIdempotencyKey = Error.Validation(
        "MEDIA.INVALID_IDEMPOTENCY_KEY",
        "Idempotency key cannot be empty.");

    public static readonly Error InvalidModerationStatus = Error.Validation(
        "MEDIA.INVALID_MODERATION_STATUS",
        "Media moderation status is invalid.");
}