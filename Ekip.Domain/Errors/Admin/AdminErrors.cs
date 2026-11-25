using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Admin;

public static class AdminErrors
{
    public static readonly Error InvalidCredentials = Error.Unauthorized(
        "ADMIN.INVALID_CREDENTIALS",
        "Invalid administrator credentials.");

    public static readonly Error AccountLocked = Error.Forbidden(
        "ADMIN.ACCOUNT_LOCKED",
        "Administrator account is temporarily locked due to repeated failed login attempts.");

    public static readonly Error AccountInactive = Error.Forbidden(
        "ADMIN.ACCOUNT_INACTIVE",
        "Administrator account is inactive.");

    public static readonly Error IpNotAllowed = Error.Forbidden(
        "ADMIN.IP_NOT_ALLOWED",
        "Access from this IP address is not allowed for this administrator account.");

    public static readonly Error TwoFactorRequired = Error.Unauthorized(
        "ADMIN.TWO_FACTOR_REQUIRED",
        "Two-factor authentication code is required.");

    public static readonly Error InvalidTotpCode = Error.Unauthorized(
        "ADMIN.INVALID_TOTP_CODE",
        "The provided two-factor authentication code is invalid.");

    public static readonly Error TwoFactorNotConfigured = Error.Conflict(
        "ADMIN.TWO_FACTOR_NOT_CONFIGURED",
        "Two-factor authentication secret has not been configured yet.");

    public static readonly Error TwoFactorAlreadyActivated = Error.Conflict(
        "ADMIN.TWO_FACTOR_ALREADY_ACTIVATED",
        "Two-factor authentication is already activated for this account.");

    public static readonly Error SessionNotFound = Error.NotFound(
        "ADMIN.SESSION_NOT_FOUND",
        "Administrator session was not found.");

    public static readonly Error SessionRevoked = Error.Unauthorized(
        "ADMIN.SESSION_REVOKED",
        "Administrator session has been revoked.");

    public static readonly Error SessionExpired = Error.Unauthorized(
        "ADMIN.SESSION_EXPIRED",
        "Administrator session has expired.");

    public static readonly Error SessionIpMismatch = Error.Unauthorized(
        "ADMIN.SESSION_IP_MISMATCH",
        "Session IP address mismatch detected. The session has been revoked.");

    public static readonly Error TokenReuseDetected = Error.Unauthorized(
        "ADMIN.TOKEN_REUSE_DETECTED",
        "Refresh token reuse detected. All administrator sessions have been revoked.");

    public static readonly Error SessionAccessDenied = Error.Forbidden(
        "ADMIN.SESSION_ACCESS_DENIED",
        "You do not have permission to manage this administrator session.");

    public static readonly Error AccountNotFound = Error.NotFound(
        "ADMIN.ACCOUNT_NOT_FOUND",
        "Administrator account was not found.");

    public static readonly Error UsernameAlreadyExists = Error.Conflict(
        "ADMIN.USERNAME_ALREADY_EXISTS",
        "An administrator with this username already exists.");

    public static readonly Error EmailAlreadyExists = Error.Conflict(
        "ADMIN.EMAIL_ALREADY_EXISTS",
        "An administrator with this email already exists.");

    public static readonly Error CannotDeactivateSelf = Error.Conflict(
        "ADMIN.CANNOT_DEACTIVATE_SELF",
        "An administrator cannot deactivate their own account.");

    public static readonly Error InvalidAdminId = Error.Validation(
        "ADMIN.INVALID_ADMIN_ID",
        "AdminId is required and cannot be empty.");

    public static readonly Error InvalidUsername = Error.Validation(
        "ADMIN.INVALID_USERNAME",
        "Administrator username format is invalid.");

    public static readonly Error InvalidEmail = Error.Validation(
        "ADMIN.INVALID_EMAIL",
        "Administrator email format is invalid.");

    public static readonly Error InvalidFirstName = Error.Validation(
        "ADMIN.INVALID_FIRST_NAME",
        "First name is required and cannot exceed 100 characters.");

    public static readonly Error InvalidLastName = Error.Validation(
        "ADMIN.INVALID_LAST_NAME",
        "Last name is required and cannot exceed 100 characters.");

    public static readonly Error InvalidPasswordHash = Error.Validation(
        "ADMIN.INVALID_PASSWORD_HASH",
        "Password hash is required and cannot exceed 512 characters.");

    public static readonly Error InvalidRole = Error.Validation(
        "ADMIN.INVALID_ROLE",
        "The specified administrator role is invalid.");

    public static readonly Error InvalidIpAddress = Error.Validation(
        "ADMIN.INVALID_IP_ADDRESS",
        "IP address is invalid or exceeds 64 characters.");

    public static readonly Error InvalidPermission = Error.Validation(
        "ADMIN.INVALID_PERMISSION",
        "Each permission must be non-empty and at most 100 characters.");

    public static readonly Error InvalidTotpSecret = Error.Validation(
        "ADMIN.INVALID_TOTP_SECRET",
        "TOTP secret is required and cannot exceed 256 characters.");

    public static readonly Error InvalidRefreshToken = Error.Validation(
        "ADMIN.INVALID_REFRESH_TOKEN",
        "Refresh token is invalid.");

    public static readonly Error InvalidUserAgent = Error.Validation(
        "ADMIN.INVALID_USER_AGENT",
        "User agent cannot exceed 500 characters.");

    public static readonly Error InvalidExpiration = Error.Validation(
        "ADMIN.INVALID_EXPIRATION",
        "Session expiration time must be in the future.");

    public static readonly Error InvalidSessionId = Error.Validation(
        "ADMIN.INVALID_SESSION_ID",
        "SessionId is required and cannot be empty.");

    public static readonly Error InvalidActionType = Error.Validation(
        "ADMIN.INVALID_ACTION_TYPE",
        "The specified audit action type is invalid.");

    public static readonly Error InvalidTargetEntity = Error.Validation(
        "ADMIN.INVALID_TARGET_ENTITY",
        "Target entity name is required and cannot exceed 100 characters.");

    public static readonly Error InvalidTargetId = Error.Validation(
        "ADMIN.INVALID_TARGET_ID",
        "TargetId is required and cannot be empty.");

    public static readonly Error InvalidJsonPayload = Error.Validation(
        "ADMIN.INVALID_JSON_PAYLOAD",
        "Audit log JSON payload is invalid.");

    public static readonly Error InvalidReason = Error.Validation(
        "ADMIN.INVALID_REASON",
        "Reason cannot exceed 1000 characters.");

    public static readonly Error InvalidPageSize = Error.Validation(
        "ADMIN.INVALID_PAGE_SIZE",
        "Page size must be between 1 and 50.");

    public static readonly Error InvalidCursor = Error.Validation(
        "ADMIN.INVALID_CURSOR",
        "The provided pagination cursor is invalid.");
}