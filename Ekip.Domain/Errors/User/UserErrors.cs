using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.User;

public static class UserErrors
{
    public static readonly Error InvalidUsername = Error.Validation(
        "USER.INVALID_USERNAME",
        "Username must be between 3 and 50 characters and contain only allowed characters.");

    public static readonly Error InvalidEmail = Error.Validation(
        "USER.INVALID_EMAIL",
        "Email format is invalid or exceeds 256 characters.");

    public static readonly Error InvalidPhoneNumber = Error.Validation(
        "USER.INVALID_PHONE_NUMBER",
        "Phone number format is invalid or exceeds 20 characters.");

    public static readonly Error MissingCredentialsOrOAuth = Error.Validation(
        "USER.MISSING_CREDENTIALS_OR_OAUTH",
        "Account must have either password credentials or an OAuth provider.");

    public static readonly Error MissingContactMethod = Error.Validation(
        "USER.MISSING_CONTACT_METHOD",
        "Account must have at least an email address or a phone number.");

    public static readonly Error InvalidPasswordHash = Error.Validation(
        "USER.INVALID_PASSWORD_HASH",
        "Password hash cannot be empty or exceed 512 characters.");

    public static readonly Error InvalidReferralCode = Error.Validation(
        "USER.INVALID_REFERRAL_CODE",
        "Referral code must be between 4 and 20 characters.");

    public static readonly Error SelfReferralNotAllowed = Error.Validation(
        "USER.SELF_REFERRAL_NOT_ALLOWED",
        "A user cannot refer themselves.");

    public static readonly Error InvalidNationalIdHash = Error.Validation(
        "USER.INVALID_NATIONAL_ID_HASH",
        "National ID hash is required and cannot exceed 128 characters.");

    public static readonly Error AlreadyBanned = Error.Conflict(
        "USER.ALREADY_BANNED",
        "User account is already banned.");

    public static readonly Error AccountNotActive = Error.Forbidden(
        "USER.ACCOUNT_NOT_ACTIVE",
        "Operation is not allowed because the account is not active.");

    public static readonly Error InvalidOAuthProvider = Error.Validation(
        "USER.INVALID_OAUTH_PROVIDER",
        "OAuth provider name and provider user ID are required.");

    public static readonly Error OAuthProviderAlreadyLinked = Error.Conflict(
        "USER.OAUTH_PROVIDER_ALREADY_LINKED",
        "This OAuth provider is already linked to the account.");

    public static readonly Error OAuthProviderNotFound = Error.NotFound(
        "USER.OAUTH_PROVIDER_NOT_FOUND",
        "Specified OAuth provider is not linked to this account.");

    public static readonly Error CannotUnlinkLastLoginMethod = Error.Conflict(
        "USER.CANNOT_UNLINK_LAST_LOGIN_METHOD",
        "Cannot unlink the only remaining login method without a password set.");

    public static readonly Error InvalidFirstName = Error.Validation(
        "USER.INVALID_FIRST_NAME",
        "First name is required and cannot exceed 100 characters.");

    public static readonly Error InvalidLastName = Error.Validation(
        "USER.INVALID_LAST_NAME",
        "Last name is required and cannot exceed 100 characters.");

    public static readonly Error InvalidGender = Error.Validation(
        "USER.INVALID_GENDER",
        "Gender value is invalid.");

    public static readonly Error UnderageUser = Error.Validation(
        "USER.UNDERAGE",
        "User must be at least 18 years old.");

    public static readonly Error InvalidBirthDate = Error.Validation(
        "USER.INVALID_BIRTH_DATE",
        "Birth date is unrealistic.");

    public static readonly Error InvalidBio = Error.Validation(
        "USER.INVALID_BIO",
        "Bio cannot exceed 1000 characters.");

    public static readonly Error InvalidJobTitle = Error.Validation(
        "USER.INVALID_JOB_TITLE",
        "Job title cannot exceed 150 characters.");

    public static readonly Error InvalidMoodWidget = Error.Validation(
        "USER.INVALID_MOOD_WIDGET",
        "Mood widget must contain at least an emoji or description.");

    public static readonly Error InvalidSocialLink = Error.Validation(
        "USER.INVALID_SOCIAL_LINK",
        "Social link platform and valid URL are required.");

    public static readonly Error TooManySocialLinks = Error.Validation(
        "USER.TOO_MANY_SOCIAL_LINKS",
        "Cannot have more than 10 social links.");

    public static readonly Error InvalidInterest = Error.Validation(
        "USER.INVALID_INTEREST",
        "Each interest tag must be non-empty and at most 100 characters.");

    public static readonly Error TooManyInterests = Error.Validation(
        "USER.TOO_MANY_INTERESTS",
        "Cannot have more than 20 interests.");

    public static readonly Error SelfRelationNotAllowed = Error.Validation(
        "USER.SELF_RELATION_NOT_ALLOWED",
        "Cannot create a relation with yourself.");

    public static readonly Error InvalidRelationTransition = Error.Conflict(
        "USER.INVALID_RELATION_TRANSITION",
        "This relation state transition is not allowed.");

    public static readonly Error UnauthorizedRelationAction = Error.Forbidden(
        "USER.UNAUTHORIZED_RELATION_ACTION",
        "Only the allowed participant can perform this relation action.");

    public static readonly Error NationalIdAlreadyVerified = Error.Conflict(
    "USER.NATIONAL_ID_ALREADY_VERIFIED",
    "National ID has already been verified and cannot be changed.");

    public static readonly Error UsernameAlreadyTaken = Error.Conflict(
        "USER.USERNAME_ALREADY_TAKEN",
        "This username is already taken.");

    public static readonly Error EmailAlreadyTaken = Error.Conflict(
        "USER.EMAIL_ALREADY_TAKEN",
        "An account with this email already exists.");

    public static readonly Error PhoneNumberAlreadyTaken = Error.Conflict(
        "USER.PHONE_NUMBER_ALREADY_TAKEN",
        "An account with this phone number already exists.");

    public static readonly Error ReferralCodeNotFound = Error.NotFound(
        "USER.REFERRAL_CODE_NOT_FOUND",
        "The provided referral code does not exist.");

    public static readonly Error UserNotFound = Error.NotFound(
        "USER.NOT_FOUND",
        "User was not found.");

    public static readonly Error RegistrationInProgress = Error.Conflict(
        "USER.REGISTRATION_IN_PROGRESS",
        "A registration request with this idempotency key is already being processed.");

    public static readonly Error ReferralCodeGenerationFailed = Error.Failure(
        "USER.REFERRAL_CODE_GENERATION_FAILED",
        "Could not generate a unique referral code. Please try again.");

    public static readonly Error InvalidIdempotencyKey = Error.Validation(
        "USER.INVALID_IDEMPOTENCY_KEY",
        "IdempotencyKey is required and cannot be empty.");

    public static readonly Error InvalidPassword = Error.Validation(
        "USER.INVALID_PASSWORD",
        "Password must be between 8 and 128 characters.");

    public static readonly Error InvalidUserId = Error.Validation(
        "USER.INVALID_USER_ID",
        "UserId is required and cannot be empty.");

    public static readonly Error InvalidCityId = Error.Validation(
        "USER.INVALID_CITY_ID",
        "CityId cannot be an empty GUID when provided.");

    public static readonly Error ProfileNotFound = Error.NotFound(
        "USER.PROFILE_NOT_FOUND",
        "The requested user profile was not found.");

    public static readonly Error RelationNotFound = Error.NotFound(
        "USER.RELATION_NOT_FOUND",
        "The relationship between these users was not found.");

    public static readonly Error RelationAlreadyPending = Error.Conflict(
        "USER.RELATION_ALREADY_PENDING",
        "A connection request is already pending between these users.");

    public static readonly Error RelationAlreadyAccepted = Error.Conflict(
        "USER.RELATION_ALREADY_ACCEPTED",
        "You are already connected with this user.");

    public static readonly Error BlockedByUser = Error.Forbidden(
        "USER.BLOCKED_BY_USER",
        "You cannot perform this action because you are blocked by this user.");

    public static readonly Error ContactsHidden = Error.Forbidden(
        "USER.CONTACTS_HIDDEN",
        "This user's friends list is private.");

    public static readonly Error TargetUserBlocked = Error.Forbidden(
        "USER.TARGET_USER_BLOCKED",
        "You cannot view this user's friends list because you have blocked this user.");

    public static readonly Error PasswordNotSet = Error.Conflict(
        "USER.PASSWORD_NOT_SET",
        "No password is set for this account. Use OTP password reset to set one.");

    public static readonly Error InvalidCurrentPassword = Error.Unauthorized(
        "USER.INVALID_CURRENT_PASSWORD",
        "The current password is incorrect.");

    public static readonly Error FaceAlreadyVerified = Error.Conflict(
        "USER.FACE_ALREADY_VERIFIED",
        "Your face is already verified.");

    public static readonly Error AvatarRequiredForFaceVerification = Error.Conflict(
        "USER.AVATAR_REQUIRED_FOR_FACE_VERIFICATION",
        "You must set a profile avatar before requesting face verification.");

    public static readonly Error FaceVerificationPending = Error.Conflict(
        "USER.FACE_VERIFICATION_PENDING",
        "A face verification request is already being processed.");

    public static readonly Error FaceVerificationCooldownActive = Error.TooManyRequests(
        "USER.FACE_VERIFICATION_COOLDOWN",
        "Please wait before submitting another face verification attempt.");

    public static readonly Error InvalidSelfieMediaAsset = Error.Validation(
        "USER.INVALID_SELFIE_MEDIA_ASSET",
        "A valid uploaded FaceVerificationSelfie media asset is required.");
}