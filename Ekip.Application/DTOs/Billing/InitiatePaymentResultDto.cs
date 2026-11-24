using Ekip.Domain.Enums.Billing;

namespace Ekip.Application.DTOs.Billing;
public sealed record InitiatePaymentResultDto(
    Guid PaymentId,
    PaymentStatus Status,
    PaymentGateway Gateway,
    decimal BaseAmount,
    decimal DiscountAmount,
    decimal WalletAmountUsed,
    decimal GatewayPayableAmount,
    string Currency,
    string? AuthorityOrToken,
    string? PaymentUrl,
    DateTime? ExpiresAtUtc);