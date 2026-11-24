using Ekip.Domain.Base;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Extensions;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Billing;

public class WalletLedger : BaseEntity, IAggregateRoot, ICreatedAuditable, IAppendOnlyEntity
{
    public Guid IdempotencyKey { get; private set; }
    public Guid WalletId { get; private set; }
    public Guid UserId { get; private set; }
    public WalletTransactionType Type { get; private set; }
    public decimal AmountDelta { get; private set; }
    public decimal BalanceAfter { get; private set; }
    public string Currency { get; private set; }
    public Guid? ReferenceEntityId { get; private set; }
    public string? Description { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private WalletLedger()
    {
        Currency = null!;
    }

    private WalletLedger(
        Guid idempotencyKey,
        Guid walletId,
        Guid userId,
        WalletTransactionType type,
        decimal amountDelta,
        decimal balanceAfter,
        string currency,
        Guid? referenceEntityId,
        string? description,
        DateTime createdAtUtc)
    {
        IdempotencyKey = idempotencyKey;
        WalletId = walletId;
        UserId = userId;
        Type = type;
        AmountDelta = amountDelta;
        BalanceAfter = balanceAfter;
        Currency = currency;
        ReferenceEntityId = referenceEntityId;
        Description = description;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<WalletLedger> Create(
        Guid idempotencyKey,
        Guid walletId,
        Guid userId,
        WalletTransactionType type,
        decimal amountDelta,
        decimal balanceAfter,
        string currency,
        DateTime utcNow,
        Guid? referenceEntityId = null,
        string? description = null)
    {
        if (idempotencyKey == Guid.Empty)
            throw new ArgumentException("IdempotencyKey cannot be empty.", nameof(idempotencyKey));
        if (walletId == Guid.Empty)
            throw new ArgumentException("WalletId cannot be empty.", nameof(walletId));
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));
        if (referenceEntityId.HasValue && referenceEntityId.Value == Guid.Empty)
            throw new ArgumentException("ReferenceEntityId cannot be empty when provided.", nameof(referenceEntityId));

        if (!Enum.IsDefined(type))
            return BillingErrors.InvalidTransactionType;

        var roundedDelta = Math.Round(amountDelta, 2);
        if (roundedDelta == 0m)
            return BillingErrors.InvalidAmount;

        var roundedBalance = Math.Round(balanceAfter, 2);
        if (roundedBalance < 0m)
            return BillingErrors.InvalidAmount;

        if (!currency.TryNormalizeCurrencyCode(out var normalizedCurrency))
            return BillingErrors.InvalidCurrency;

        var normalizedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (normalizedDescription is { Length: > 500 })
            return BillingErrors.InvalidDescription;

        return new WalletLedger(
            idempotencyKey,
            walletId,
            userId,
            type,
            roundedDelta,
            roundedBalance,
            normalizedCurrency,
            referenceEntityId,
            normalizedDescription,
            utcNow);
    }
}