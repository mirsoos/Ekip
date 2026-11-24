using Ekip.Domain.Enums.Billing;

namespace Ekip.Application.DTOs.Billing;
public sealed record WalletLedgerItemDto(
    Guid Id,
    Guid WalletId,
    WalletTransactionType Type,
    decimal AmountDelta,
    decimal BalanceAfter,
    string Currency,
    Guid? ReferenceEntityId,
    string? Description,
    DateTime CreatedAtUtc);