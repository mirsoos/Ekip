using Ekip.Domain.Enums.Billing;

namespace Ekip.Application.DTOs.Billing;
public sealed record VerifyPaymentResultDto(
    Guid PaymentId,
    PaymentStatus Status,
    string? ReferenceId,
    string? FailureReason,
    DateTime? PaidAtUtc);