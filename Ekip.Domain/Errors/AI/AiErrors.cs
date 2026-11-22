using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.AI;

public static class AiErrors
{
    public static readonly Error InvalidVectorDimensions = Error.Validation(
        "AI.INVALID_VECTOR_DIMENSIONS",
        "Identity vector must contain exactly 1536 dimensions.");

    public static readonly Error InvalidVectorValues = Error.Validation(
        "AI.INVALID_VECTOR_VALUES",
        "Identity vector must contain only finite floating-point values.");

    public static readonly Error InvalidPersonaSummary = Error.Validation(
        "AI.INVALID_PERSONA_SUMMARY",
        "AI persona summary cannot exceed 4000 characters.");

    public static readonly Error InvalidBirthYear = Error.Validation(
        "AI.INVALID_BIRTH_YEAR",
        "Birth year is invalid for an adult user.");

    public static readonly Error InvalidLevel = Error.Validation(
        "AI.INVALID_LEVEL",
        "User level cannot be less than 1.");

    public static readonly Error InvalidContextMode = Error.Validation(
        "AI.INVALID_CONTEXT_MODE",
        "AI conversation context mode is invalid.");

    public static readonly Error InvalidConversationTitle = Error.Validation(
        "AI.INVALID_CONVERSATION_TITLE",
        "AI conversation title must be between 1 and 200 characters.");

    public static readonly Error InvalidMessageContent = Error.Validation(
        "AI.INVALID_MESSAGE_CONTENT",
        "AI message content is required and cannot exceed 8000 characters.");

    public static readonly Error InvalidTokensUsed = Error.Validation(
        "AI.INVALID_TOKENS_USED",
        "Tokens used must be a non-negative value within valid range.");

    public static readonly Error InvalidSuggestedEkips = Error.Validation(
        "AI.INVALID_SUGGESTED_EKIPS",
        "Suggested Ekip IDs must be valid non-empty identifiers and cannot exceed 20 items.");

    public static readonly Error ConversationNotFound = Error.NotFound(
        "AI.CONVERSATION_NOT_FOUND",
        "AI conversation was not found.");

    public static readonly Error ConversationAccessDenied = Error.Forbidden(
        "AI.CONVERSATION_ACCESS_DENIED",
        "You do not have access to this AI conversation.");

    public static readonly Error ConversationDeleted = Error.Conflict(
        "AI.CONVERSATION_DELETED",
        "AI conversation has already been deleted.");

    public static readonly Error ConversationBusy = Error.Conflict(
        "AI.CONVERSATION_BUSY",
        "Another message is currently being processed for this AI conversation.");

    public static readonly Error ProviderUnavailable = Error.Failure(
        "AI.PROVIDER_UNAVAILABLE",
        "AI companion service is temporarily unavailable.");

    public static readonly Error InvalidUserId = Error.Validation(
        "AI.INVALID_USER_ID",
        "User identifier is required.");

    public static readonly Error InvalidConversationId = Error.Validation(
        "AI.INVALID_CONVERSATION_ID",
        "AI conversation identifier is required.");

    public static readonly Error InvalidIdempotencyKey = Error.Validation(
        "AI.INVALID_IDEMPOTENCY_KEY",
        "Idempotency key is required.");

    public static readonly Error InvalidPageSize = Error.Validation(
        "AI.INVALID_PAGE_SIZE",
        "Page size must be between 1 and 50.");

    public static readonly Error DailyQuotaExceeded = Error.Conflict(
        "AI.DAILY_QUOTA_EXCEEDED",
        "You have reached your daily AI message limit.");
}