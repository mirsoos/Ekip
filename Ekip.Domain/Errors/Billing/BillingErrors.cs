using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Billing;

public static class BillingErrors
{
    public static readonly Error InvalidWalletId = Error.Validation(
        "BILLING.INVALID_WALLET_ID",
        "WalletId is required and cannot be empty.");

    public static readonly Error InvalidWalletLabel = Error.Validation(
        "BILLING.INVALID_WALLET_LABEL",
        "Wallet label cannot exceed 60 characters.");

    public static readonly Error InvalidCurrency = Error.Validation(
        "BILLING.INVALID_CURRENCY",
        "Currency must be a valid 3-letter ISO 4217 code.");

    public static readonly Error InvalidAmount = Error.Validation(
        "BILLING.INVALID_AMOUNT",
        "Amount must be a valid positive financial value.");

    public static readonly Error InvalidPaymentPurpose = Error.Validation(
        "BILLING.INVALID_PAYMENT_PURPOSE",
        "The specified payment purpose is invalid.");

    public static readonly Error InvalidPaymentGateway = Error.Validation(
        "BILLING.INVALID_PAYMENT_GATEWAY",
        "The specified payment gateway is invalid.");

    public static readonly Error InvalidTransactionType = Error.Validation(
        "BILLING.INVALID_TRANSACTION_TYPE",
        "The specified wallet transaction type is invalid.");

    public static readonly Error InvalidReferenceEntityId = Error.Validation(
        "BILLING.INVALID_REFERENCE_ENTITY_ID",
        "ReferenceEntityId is required and cannot be empty.");

    public static readonly Error InvalidPaymentId = Error.Validation(
        "BILLING.INVALID_PAYMENT_ID",
        "PaymentTransactionId is required and cannot be empty.");

    public static readonly Error InvalidAuthorityOrToken = Error.Validation(
        "BILLING.INVALID_AUTHORITY_OR_TOKEN",
        "Payment gateway authority or token is required and cannot exceed 256 characters.");

    public static readonly Error InvalidReferenceId = Error.Validation(
        "BILLING.INVALID_REFERENCE_ID",
        "Payment gateway reference ID is required and cannot exceed 256 characters.");

    public static readonly Error InvalidDescription = Error.Validation(
        "BILLING.INVALID_DESCRIPTION",
        "Description cannot exceed 500 characters.");

    public static readonly Error InvalidFailureReason = Error.Validation(
        "BILLING.INVALID_FAILURE_REASON",
        "Failure reason is required and cannot exceed 1000 characters.");

    public static readonly Error InvalidExpiration = Error.Validation(
        "BILLING.INVALID_EXPIRATION",
        "Payment expiration time must be in the future.");

    public static readonly Error InvalidPageSize = Error.Validation(
        "BILLING.INVALID_PAGE_SIZE",
        "Page size must be between 1 and 50.");

    public static readonly Error InvalidCursor = Error.Validation(
        "BILLING.INVALID_CURSOR",
        "The provided pagination cursor is invalid.");

    public static readonly Error WalletNotFound = Error.NotFound(
        "BILLING.WALLET_NOT_FOUND",
        "The specified wallet was not found.");

    public static readonly Error PaymentNotFound = Error.NotFound(
        "BILLING.PAYMENT_NOT_FOUND",
        "The specified payment transaction was not found.");

    public static readonly Error WalletAlreadyExistsForCurrency = Error.Conflict(
        "BILLING.WALLET_ALREADY_EXISTS_FOR_CURRENCY",
        "You already have a wallet for this currency.");

    public static readonly Error WalletNotActive = Error.Conflict(
        "BILLING.WALLET_NOT_ACTIVE",
        "This wallet is not active.");

    public static readonly Error WalletHasNonZeroBalance = Error.Conflict(
        "BILLING.WALLET_HAS_NON_ZERO_BALANCE",
        "A wallet with remaining or locked balance cannot be deactivated.");

    public static readonly Error WalletCurrencyMismatch = Error.Validation(
        "BILLING.WALLET_CURRENCY_MISMATCH",
        "The selected wallet currency does not match the payment currency.");

    public static readonly Error WalletAccessDenied = Error.Forbidden(
        "BILLING.WALLET_ACCESS_DENIED",
        "You do not have permission to access this wallet.");

    public static readonly Error WalletRequired = Error.Validation(
        "BILLING.WALLET_REQUIRED",
        "A wallet must be specified for this operation.");

    public static readonly Error InsufficientAvailableBalance = Error.Conflict(
        "BILLING.INSUFFICIENT_AVAILABLE_BALANCE",
        "Insufficient available balance in the selected wallet.");

    public static readonly Error InsufficientLockedBalance = Error.Conflict(
        "BILLING.INSUFFICIENT_LOCKED_BALANCE",
        "Insufficient locked balance in the selected wallet.");

    public static readonly Error InvalidPaymentStateTransition = Error.Conflict(
        "BILLING.INVALID_PAYMENT_STATE_TRANSITION",
        "This payment state transition is not allowed.");

    public static readonly Error PaymentExpired = Error.Conflict(
        "BILLING.PAYMENT_EXPIRED",
        "This payment session has expired.");

    public static readonly Error PaymentInProgress = Error.Conflict(
        "BILLING.PAYMENT_IN_PROGRESS",
        "A payment request with this idempotency key is already being processed.");

    public static readonly Error PaymentAccessDenied = Error.Forbidden(
        "BILLING.PAYMENT_ACCESS_DENIED",
        "You do not have permission to access this payment transaction.");

    public static readonly Error UnsupportedPaymentPurpose = Error.Validation(
        "BILLING.UNSUPPORTED_PAYMENT_PURPOSE",
        "The specified payment purpose is not supported yet.");

    public static readonly Error GatewayRequiredForPayableAmount = Error.Validation(
        "BILLING.GATEWAY_REQUIRED_FOR_PAYABLE_AMOUNT",
        "An external payment gateway is required when the remaining payable amount is greater than zero.");

    public static readonly Error WalletNotAllowedForTopUp = Error.Validation(
        "BILLING.WALLET_NOT_ALLOWED_FOR_TOP_UP",
        "Wallet balance cannot be used to pay for a wallet top-up.");

    public static readonly Error PromoCodeNotAllowedForTopUp = Error.Validation(
        "BILLING.PROMO_CODE_NOT_ALLOWED_FOR_TOP_UP",
        "Promo codes cannot be applied to wallet top-up transactions.");

    public static readonly Error GatewayError = Error.Failure(
        "BILLING.GATEWAY_ERROR",
        "The payment gateway failed to process the request.");

    public static readonly Error SubscriptionPlanNotFound = Error.NotFound(
        "BILLING.SUBSCRIPTION_PLAN_NOT_FOUND",
        "The specified subscription plan was not found.");

    public static readonly Error SubscriptionPlanNotActive = Error.Conflict(
        "BILLING.SUBSCRIPTION_PLAN_NOT_ACTIVE",
        "The specified subscription plan is not active.");

    public static readonly Error PromoCodeNotFound = Error.NotFound(
        "BILLING.PROMO_CODE_NOT_FOUND",
        "The specified promo code was not found.");
}