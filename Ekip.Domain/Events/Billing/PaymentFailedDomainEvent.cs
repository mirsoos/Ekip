using Ekip.Domain.Base;
using Ekip.Domain.Enums.Billing;

namespace Ekip.Domain.Events.Billing;

public sealed record PaymentFailedDomainEvent(
    Guid PaymentTransactionId,
    Guid UserId,
    PaymentPurpose Purpose,
    Guid? WalletId,
    decimal WalletAmountUsed,
    string? FailureReason,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);