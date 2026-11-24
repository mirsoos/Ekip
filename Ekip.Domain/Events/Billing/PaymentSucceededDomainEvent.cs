using Ekip.Domain.Base;
using Ekip.Domain.Enums.Billing;

namespace Ekip.Domain.Events.Billing;

public sealed record PaymentSucceededDomainEvent(
    Guid PaymentTransactionId,
    Guid UserId,
    PaymentPurpose Purpose,
    Guid ReferenceEntityId,
    Guid? WalletId,
    decimal BaseAmount,
    decimal DiscountAmount,
    decimal WalletAmountUsed,
    decimal GatewayPayableAmount,
    string Currency,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);