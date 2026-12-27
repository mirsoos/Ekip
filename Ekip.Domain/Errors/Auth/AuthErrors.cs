using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Auth;

public static class AuthErrors
{
    public static readonly Error OAuthEmailUnverified = Error.Validation(
        "AUTH.OAUTH_EMAIL_UNVERIFIED",
        "Verify your email address with the identity provider before registering.");

    public static readonly Error RegistrationProofInvalid = Error.Validation(
        "AUTH.REGISTRATION_PROOF_INVALID",
        "Verify each supplied contact before registration.");

    public static readonly Error PrimaryLoginRequired = Error.Forbidden(
        "AUTH.PRIMARY_LOGIN_REQUIRED",
        "Sign in with a password or a linked provider before two-factor verification.");

    public static readonly Error InvalidCredentials = Error.Unauthorized(
        "AUTH.INVALID_CREDENTIALS",
        "Invalid login credentials.");

    public static readonly Error AccountSuspended = Error.Forbidden(
        "AUTH.ACCOUNT_SUSPENDED",
        "Your account is currently suspended.");

    public static readonly Error AccountBanned = Error.Forbidden(
        "AUTH.ACCOUNT_BANNED",
        "Your account has been permanently banned.");

    public static readonly Error InvalidIdentifierType = Error.Validation(
        "AUTH.INVALID_IDENTIFIER_TYPE",
        "The specified login identifier type is invalid.");

    public static readonly Error InvalidIdentifier = Error.Validation(
        "AUTH.INVALID_IDENTIFIER",
        "Login identifier is required.");

    public static readonly Error InvalidDeviceId = Error.Validation(
        "AUTH.INVALID_DEVICE_ID",
        "Device ID is required and cannot exceed 128 characters.");

    public static readonly Error InvalidDeviceType = Error.Validation(
        "AUTH.INVALID_DEVICE_TYPE",
        "The specified device type is invalid.");

    public static readonly Error InvalidDeviceName = Error.Validation(
        "AUTH.INVALID_DEVICE_NAME",
        "Device name cannot exceed 150 characters.");

    public static readonly Error InvalidAppVersion = Error.Validation(
        "AUTH.INVALID_APP_VERSION",
        "App version cannot exceed 30 characters.");

    public static readonly Error InvalidPushToken = Error.Validation(
        "AUTH.INVALID_PUSH_TOKEN",
        "Push notification token cannot exceed 512 characters.");

    public static readonly Error InvalidIpAddress = Error.Validation(
        "AUTH.INVALID_IP_ADDRESS",
        "IP address cannot exceed 64 characters.");

    public static readonly Error InvalidRefreshToken = Error.Validation(
        "AUTH.INVALID_REFRESH_TOKEN",
        "Refresh token is invalid.");

    public static readonly Error InvalidRevokeReason = Error.Validation(
        "AUTH.INVALID_REVOKE_REASON",
        "The specified revoke reason is invalid.");

    public static readonly Error InvalidExpiration = Error.Validation(
        "AUTH.INVALID_EXPIRATION",
        "Session expiration time must be in the future.");

    public static readonly Error InvalidSessionId = Error.Validation(
        "AUTH.INVALID_SESSION_ID",
        "SessionId is required and cannot be empty.");

    public static readonly Error SessionNotFound = Error.NotFound(
        "AUTH.SESSION_NOT_FOUND",
        "The specified device session was not found.");

    public static readonly Error SessionRevoked = Error.Unauthorized(
        "AUTH.SESSION_REVOKED",
        "This session has been revoked.");

    public static readonly Error SessionExpired = Error.Unauthorized(
        "AUTH.SESSION_EXPIRED",
        "This session has expired.");

    public static readonly Error TokenReuseDetected = Error.Unauthorized(
        "AUTH.TOKEN_REUSE_DETECTED",
        "Refresh token reuse detected. All active sessions have been revoked for security.");

    public static readonly Error SessionAccessDenied = Error.Forbidden(
        "AUTH.SESSION_ACCESS_DENIED",
        "You do not have permission to manage this session.");

    public static readonly Error InvalidPageSize = Error.Validation(
    "AUTH.INVALID_PAGE_SIZE",
    "Page size must be between 1 and 50.");

    public static readonly Error InvalidCursor = Error.Validation(
        "AUTH.INVALID_CURSOR",
        "The provided pagination cursor is invalid.");

    public static readonly Error InvalidOAuthProvider = Error.Validation(
        "AUTH.INVALID_OAUTH_PROVIDER",
        "The specified OAuth provider is not supported.");

    public static readonly Error InvalidOAuthIdToken = Error.Validation(
        "AUTH.INVALID_OAUTH_ID_TOKEN",
        "OAuth ID token is required and must be well-formed.");

    public static readonly Error OAuthTokenVerificationFailed = Error.Unauthorized(
        "AUTH.OAUTH_TOKEN_VERIFICATION_FAILED",
        "OAuth ID token could not be verified.");

    public static readonly Error OAuthRegistrationTokenInvalidOrExpired = Error.Unauthorized(
        "AUTH.OAUTH_REGISTRATION_TOKEN_INVALID_OR_EXPIRED",
        "OAuth registration session is invalid or has expired.");

    public static readonly Error OAuthAccountAlreadyLinkedToAnotherUser = Error.Conflict(
        "AUTH.OAUTH_ACCOUNT_ALREADY_LINKED_TO_ANOTHER_USER",
        "This OAuth account is already linked to another user.");

    public static readonly Error OAuthOperationInProgress = Error.Conflict(
        "AUTH.OAUTH_OPERATION_IN_PROGRESS",
        "An OAuth authentication or linking operation is already in progress.");

    public static readonly Error OAuthProviderUnavailable = Error.Failure(
        "AUTH.OAUTH_PROVIDER_UNAVAILABLE",
        "OAuth identity provider is temporarily unavailable.");

    public static readonly Error InvalidOtpPurpose = Error.Validation(
        "AUTH.INVALID_OTP_PURPOSE",
        "The specified OTP purpose is invalid.");

    public static readonly Error InvalidOtpChannel = Error.Validation(
        "AUTH.INVALID_OTP_CHANNEL",
        "The specified OTP delivery channel is invalid.");

    public static readonly Error InvalidOtpCode = Error.Validation(
        "AUTH.INVALID_OTP_CODE",
        "OTP code format is invalid.");

    public static readonly Error OtpCooldownActive = Error.Conflict(
        "AUTH.OTP_COOLDOWN_ACTIVE",
        "Please wait before requesting another verification code.");

    public static readonly Error OtpInvalidOrExpired = Error.Unauthorized(
        "AUTH.OTP_INVALID_OR_EXPIRED",
        "Verification code is invalid or has expired.");

    public static readonly Error OtpMaxAttemptsExceeded = Error.Unauthorized(
        "AUTH.OTP_MAX_ATTEMPTS_EXCEEDED",
        "Maximum verification attempts exceeded. Please request a new code.");

    public static readonly Error OtpDeliveryFailed = Error.Failure(
        "AUTH.OTP_DELIVERY_FAILED",
        "Failed to deliver the verification code. Please try again shortly.");

    public static readonly Error OtpOperationInProgress = Error.Conflict(
        "AUTH.OTP_OPERATION_IN_PROGRESS",
        "An OTP operation for this target is already in progress.");

    public static readonly Error TwoFactorTargetMissing = Error.Validation(
        "AUTH.TWO_FACTOR_TARGET_MISSING",
        "Account does not have a verified contact method for the selected two-factor channel.");
}