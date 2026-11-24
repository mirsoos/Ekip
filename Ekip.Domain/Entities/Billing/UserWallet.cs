using Ekip.Domain.Base;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Events.Billing;
using Ekip.Domain.Extensions;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Billing;

public class UserWallet : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public Guid UserId { get; private set; }
    public string Currency { get; private set; }
    public string? Label { get; private set; }
    public bool IsDefault { get; private set; }
    public bool IsActive { get; private set; } = true;
    public decimal Balance { get; private set; }
    public decimal LockedBalance { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    public decimal AvailableBalance => Balance - LockedBalance;

    private UserWallet()
    {
        Currency = null!;
    }

    private UserWallet(
        Guid userId,
        string currency,
        string? label,
        bool isDefault,
        DateTime createdAtUtc)
    {
        UserId = userId;
        Currency = currency;
        Label = label;
        IsDefault = isDefault;
        IsActive = true;
        Balance = 0m;
        LockedBalance = 0m;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<UserWallet> Create(
        Guid userId,
        string currency,
        DateTime utcNow,
        string? label = null,
        bool isDefault = false)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        if (!currency.TryNormalizeCurrencyCode(out var normalizedCurrency))
            return BillingErrors.InvalidCurrency;

        var normalizedLabel = string.IsNullOrWhiteSpace(label) ? null : label.Trim();
        if (normalizedLabel is { Length: > 60 })
            return BillingErrors.InvalidWalletLabel;

        return new UserWallet(
            userId,
            normalizedCurrency,
            normalizedLabel,
            isDefault,
            utcNow);
    }

    public Result UpdateSettings(string? label, bool isDefault)
    {
        if (!IsActive)
            return BillingErrors.WalletNotActive;

        var normalizedLabel = string.IsNullOrWhiteSpace(label) ? null : label.Trim();
        if (normalizedLabel is { Length: > 60 })
            return BillingErrors.InvalidWalletLabel;

        Label = normalizedLabel;
        IsDefault = isDefault;
        return Result.Success();
    }

    public void SetDefault(bool isDefault) => IsDefault = isDefault;

    public Result Deactivate()
    {
        if (!IsActive)
            return Result.Success();

        if (Balance != 0m || LockedBalance != 0m)
            return BillingErrors.WalletHasNonZeroBalance;

        IsActive = false;
        IsDefault = false;
        return Result.Success();
    }

    public void Activate() => IsActive = true;

    public Result Credit(decimal amount, WalletTransactionType transactionType, DateTime utcNow)
    {
        if (!IsActive)
            return BillingErrors.WalletNotActive;

        if (!Enum.IsDefined(transactionType))
            return BillingErrors.InvalidTransactionType;

        var rounded = Math.Round(amount, 2);
        if (rounded <= 0m)
            return BillingErrors.InvalidAmount;

        Balance += rounded;
        AddDomainEvent(new WalletBalanceChangedDomainEvent(
            Id,
            UserId,
            transactionType,
            rounded,
            Balance,
            Currency,
            utcNow));

        return Result.Success();
    }

    public Result DebitDirectly(decimal amount, WalletTransactionType transactionType, DateTime utcNow)
    {
        if (!IsActive)
            return BillingErrors.WalletNotActive;

        if (!Enum.IsDefined(transactionType))
            return BillingErrors.InvalidTransactionType;

        var rounded = Math.Round(amount, 2);
        if (rounded <= 0m)
            return BillingErrors.InvalidAmount;

        if (AvailableBalance < rounded)
            return BillingErrors.InsufficientAvailableBalance;

        Balance -= rounded;
        AddDomainEvent(new WalletBalanceChangedDomainEvent(
            Id,
            UserId,
            transactionType,
            -rounded,
            Balance,
            Currency,
            utcNow));

        return Result.Success();
    }

    public Result LockFunds(decimal amount)
    {
        if (!IsActive)
            return BillingErrors.WalletNotActive;

        var rounded = Math.Round(amount, 2);
        if (rounded <= 0m)
            return BillingErrors.InvalidAmount;

        if (AvailableBalance < rounded)
            return BillingErrors.InsufficientAvailableBalance;

        LockedBalance += rounded;
        return Result.Success();
    }

    public Result CaptureLockedFunds(decimal amount, WalletTransactionType transactionType, DateTime utcNow)
    {
        if (!Enum.IsDefined(transactionType))
            return BillingErrors.InvalidTransactionType;

        var rounded = Math.Round(amount, 2);
        if (rounded <= 0m)
            return BillingErrors.InvalidAmount;

        if (LockedBalance < rounded || Balance < rounded)
            return BillingErrors.InsufficientLockedBalance;

        LockedBalance -= rounded;
        Balance -= rounded;

        AddDomainEvent(new WalletBalanceChangedDomainEvent(
            Id,
            UserId,
            transactionType,
            -rounded,
            Balance,
            Currency,
            utcNow));

        return Result.Success();
    }

    public Result ReleaseLockedFunds(decimal amount)
    {
        var rounded = Math.Round(amount, 2);
        if (rounded <= 0m)
            return BillingErrors.InvalidAmount;

        if (LockedBalance < rounded)
            return BillingErrors.InsufficientLockedBalance;

        LockedBalance -= rounded;
        return Result.Success();
    }
}