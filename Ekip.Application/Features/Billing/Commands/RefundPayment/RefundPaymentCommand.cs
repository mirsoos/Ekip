using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Billing.Commands.RefundPayment;

public sealed record RefundPaymentCommand(
    Guid IdempotencyKey,
    Guid AdminId,
    Guid PaymentId,
    string? Description = null) : ICommand<decimal>;