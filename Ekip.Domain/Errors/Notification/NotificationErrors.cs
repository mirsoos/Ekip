using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Notification;

public static class NotificationErrors
{
    public static readonly Error InvalidNotificationId = Error.Validation(
        "NOTIFICATION.INVALID_ID",
        "NotificationId is required and cannot be empty.");

    public static readonly Error InvalidType = Error.Validation(
        "NOTIFICATION.INVALID_TYPE",
        "The specified notification type is invalid.");

    public static readonly Error CannotNotifySelf = Error.Validation(
        "NOTIFICATION.CANNOT_NOTIFY_SELF",
        "ActorId cannot be the same as RecipientId.");

    public static readonly Error InvalidTitle = Error.Validation(
        "NOTIFICATION.INVALID_TITLE",
        "Notification title must be between 1 and 200 characters.");

    public static readonly Error InvalidBody = Error.Validation(
        "NOTIFICATION.INVALID_BODY",
        "Notification body must be between 1 and 1000 characters.");

    public static readonly Error InvalidDeepLink = Error.Validation(
        "NOTIFICATION.INVALID_DEEP_LINK",
        "Deep link must not exceed 500 characters and must start with '/', 'ekip://', or 'https://'.");

    public static readonly Error NotificationNotFound = Error.NotFound(
        "NOTIFICATION.NOT_FOUND",
        "The specified notification was not found.");

    public static readonly Error UnauthorizedAccess = Error.Forbidden(
        "NOTIFICATION.UNAUTHORIZED_ACCESS",
        "You do not have permission to access or modify this notification.");
}