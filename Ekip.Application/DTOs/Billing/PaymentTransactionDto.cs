using Ekip.Domain.Enums.Billing;

namespace Ekip.Application.DTOs.Billing;
public sealed record PaymentTransactionDto(
    Guid PaymentId,
    Guid UserId,
    Guid? WalletId,
    PaymentPurpose Purpose,
    Guid ReferenceEntityId,
    Guid? PromoCodeId,
    decimal BaseAmount,
    decimal DiscountAmount,
    decimal WalletAmountUsed,
    decimal GatewayPayableAmount,
    string Currency,
    PaymentGateway Gateway,
    string? AuthorityOrToken,
    string? ReferenceId,
    PaymentStatus Status,
    string? FailureReason,
    DateTime? ExpiresAtUtc,
    DateTime? PaidAtUtc,
    DateTime? RefundedAtUtc,
    DateTime CreatedAtUtc);