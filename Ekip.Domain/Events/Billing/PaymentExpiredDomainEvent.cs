using Ekip.Domain.Base;
using Ekip.Domain.Enums.Billing;

namespace Ekip.Domain.Events.Billing;

public sealed record PaymentExpiredDomainEvent(
    Guid PaymentTransactionId,
    Guid UserId,
    PaymentPurpose Purpose,
    Guid? WalletId,
    decimal WalletAmountUsed,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);