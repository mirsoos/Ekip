using Ekip.Domain.Base;
using Ekip.Domain.Enums.Billing;

namespace Ekip.Domain.Events.Billing;

public sealed record WalletBalanceChangedDomainEvent(
    Guid WalletId,
    Guid UserId,
    WalletTransactionType TransactionType,
    decimal AmountDelta,
    decimal BalanceAfter,
    string Currency,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);