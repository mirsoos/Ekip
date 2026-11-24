using Ekip.Domain.Base;
using Ekip.Domain.Enums.Billing;

namespace Ekip.Domain.Events.Billing;

public sealed record PaymentRefundedDomainEvent(
    Guid PaymentTransactionId,
    Guid UserId,
    PaymentPurpose Purpose,
    Guid ReferenceEntityId,
    Guid? WalletId,
    decimal RefundedAmount,
    string Currency,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);