using Ekip.Domain.Base;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Events.Billing;
using Ekip.Domain.Extensions;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Billing;

public class PaymentTransaction : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public Guid IdempotencyKey { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? WalletId { get; private set; }
    public PaymentPurpose Purpose { get; private set; }
    public Guid ReferenceEntityId { get; private set; }
    public Guid? PromoCodeId { get; private set; }
    public decimal BaseAmount { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal WalletAmountUsed { get; private set; }
    public decimal GatewayPayableAmount { get; private set; }
    public string Currency { get; private set; }
    public PaymentGateway Gateway { get; private set; }
    public string? AuthorityOrToken { get; private set; }
    public string? ReferenceId { get; private set; }
    public PaymentStatus Status { get; private set; } = PaymentStatus.Pending;
    public string? FailureReason { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }
    public DateTime? PaidAtUtc { get; private set; }
    public DateTime? RefundedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private PaymentTransaction()
    {
        Currency = null!;
    }

    private PaymentTransaction(
        Guid idempotencyKey,
        Guid userId,
        Guid? walletId,
        PaymentPurpose purpose,
        Guid referenceEntityId,
        Guid? promoCodeId,
        decimal baseAmount,
        decimal discountAmount,
        decimal walletAmountUsed,
        decimal gatewayPayableAmount,
        string currency,
        PaymentGateway gateway,
        string? authorityOrToken,
        PaymentStatus status,
        DateTime? expiresAtUtc,
        DateTime? paidAtUtc,
        DateTime createdAtUtc)
    {
        IdempotencyKey = idempotencyKey;
        UserId = userId;
        WalletId = walletId;
        Purpose = purpose;
        ReferenceEntityId = referenceEntityId;
        PromoCodeId = promoCodeId;
        BaseAmount = baseAmount;
        DiscountAmount = discountAmount;
        WalletAmountUsed = walletAmountUsed;
        GatewayPayableAmount = gatewayPayableAmount;
        Currency = currency;
        Gateway = gateway;
        AuthorityOrToken = authorityOrToken;
        Status = status;
        ExpiresAtUtc = expiresAtUtc;
        PaidAtUtc = paidAtUtc;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<PaymentTransaction> CreateInstantSucceeded(
        Guid idempotencyKey,
        Guid userId,
        PaymentPurpose purpose,
        Guid referenceEntityId,
        decimal baseAmount,
        decimal discountAmount,
        decimal walletAmountUsed,
        string currency,
        DateTime utcNow,
        Guid? walletId = null,
        Guid? promoCodeId = null)
    {
        ValidateCommonGuids(idempotencyKey, userId, referenceEntityId, walletId, promoCodeId);

        if (!Enum.IsDefined(purpose))
            return BillingErrors.InvalidPaymentPurpose;

        if (!currency.TryNormalizeCurrencyCode(out var normalizedCurrency))
            return BillingErrors.InvalidCurrency;

        var roundedBase = Math.Round(baseAmount, 2);
        var roundedDiscount = Math.Round(discountAmount, 2);
        var roundedWallet = Math.Round(walletAmountUsed, 2);

        if (roundedBase < 0m || roundedDiscount < 0m || roundedWallet < 0m)
            return BillingErrors.InvalidAmount;

        if (roundedWallet > 0m && !walletId.HasValue)
            return BillingErrors.WalletRequired;

        var payable = roundedBase - roundedDiscount - roundedWallet;
        if (payable != 0m)
            return BillingErrors.GatewayRequiredForPayableAmount;

        var tx = new PaymentTransaction(
            idempotencyKey,
            userId,
            walletId,
            purpose,
            referenceEntityId,
            promoCodeId,
            roundedBase,
            roundedDiscount,
            roundedWallet,
            0m,
            normalizedCurrency,
            PaymentGateway.InternalWallet,
            authorityOrToken: null,
            status: PaymentStatus.Succeeded,
            expiresAtUtc: null,
            paidAtUtc: utcNow,
            createdAtUtc: utcNow);

        tx.AddDomainEvent(new PaymentSucceededDomainEvent(
            tx.Id,
            tx.UserId,
            tx.Purpose,
            tx.ReferenceEntityId,
            tx.WalletId,
            tx.BaseAmount,
            tx.DiscountAmount,
            tx.WalletAmountUsed,
            tx.GatewayPayableAmount,
            tx.Currency,
            utcNow));

        return tx;
    }

    public static Result<PaymentTransaction> CreatePendingGateway(
        Guid idempotencyKey,
        Guid userId,
        PaymentPurpose purpose,
        Guid referenceEntityId,
        decimal baseAmount,
        decimal discountAmount,
        decimal walletAmountUsed,
        string currency,
        PaymentGateway gateway,
        string authorityOrToken,
        DateTime expiresAtUtc,
        DateTime utcNow,
        Guid? walletId = null,
        Guid? promoCodeId = null)
    {
        ValidateCommonGuids(idempotencyKey, userId, referenceEntityId, walletId, promoCodeId);

        if (!Enum.IsDefined(purpose))
            return BillingErrors.InvalidPaymentPurpose;

        if (!Enum.IsDefined(gateway) || gateway == PaymentGateway.InternalWallet)
            return BillingErrors.InvalidPaymentGateway;

        if (!currency.TryNormalizeCurrencyCode(out var normalizedCurrency))
            return BillingErrors.InvalidCurrency;

        if (string.IsNullOrWhiteSpace(authorityOrToken) || authorityOrToken.Trim().Length > 256)
            return BillingErrors.InvalidAuthorityOrToken;

        if (expiresAtUtc <= utcNow)
            return BillingErrors.InvalidExpiration;

        var roundedBase = Math.Round(baseAmount, 2);
        var roundedDiscount = Math.Round(discountAmount, 2);
        var roundedWallet = Math.Round(walletAmountUsed, 2);

        if (roundedBase <= 0m || roundedDiscount < 0m || roundedWallet < 0m)
            return BillingErrors.InvalidAmount;

        if (roundedWallet > 0m && !walletId.HasValue)
            return BillingErrors.WalletRequired;

        var payable = roundedBase - roundedDiscount - roundedWallet;
        if (payable <= 0m)
            return BillingErrors.InvalidAmount;

        return new PaymentTransaction(
            idempotencyKey,
            userId,
            walletId,
            purpose,
            referenceEntityId,
            promoCodeId,
            roundedBase,
            roundedDiscount,
            roundedWallet,
            payable,
            normalizedCurrency,
            gateway,
            authorityOrToken.Trim(),
            PaymentStatus.Pending,
            expiresAtUtc,
            paidAtUtc: null,
            createdAtUtc: utcNow);
    }

    public bool IsExpiredAt(DateTime utcNow) =>
        Status == PaymentStatus.Pending && ExpiresAtUtc.HasValue && ExpiresAtUtc.Value <= utcNow;

    public Result MarkSucceeded(string referenceId, DateTime utcNow)
    {
        if (Status != PaymentStatus.Pending)
            return BillingErrors.InvalidPaymentStateTransition;

        if (string.IsNullOrWhiteSpace(referenceId) || referenceId.Trim().Length > 256)
            return BillingErrors.InvalidReferenceId;

        Status = PaymentStatus.Succeeded;
        ReferenceId = referenceId.Trim();
        PaidAtUtc = utcNow;

        AddDomainEvent(new PaymentSucceededDomainEvent(
            Id,
            UserId,
            Purpose,
            ReferenceEntityId,
            WalletId,
            BaseAmount,
            DiscountAmount,
            WalletAmountUsed,
            GatewayPayableAmount,
            Currency,
            utcNow));

        return Result.Success();
    }

    public Result MarkFailed(string failureReason, DateTime utcNow)
    {
        if (Status != PaymentStatus.Pending)
            return BillingErrors.InvalidPaymentStateTransition;

        if (string.IsNullOrWhiteSpace(failureReason) || failureReason.Trim().Length > 1000)
            return BillingErrors.InvalidFailureReason;

        Status = PaymentStatus.Failed;
        FailureReason = failureReason.Trim();

        AddDomainEvent(new PaymentFailedDomainEvent(
            Id,
            UserId,
            Purpose,
            WalletId,
            WalletAmountUsed,
            FailureReason,
            utcNow));

        return Result.Success();
    }

    public Result MarkExpired(DateTime utcNow)
    {
        if (Status != PaymentStatus.Pending)
            return BillingErrors.InvalidPaymentStateTransition;

        if (!ExpiresAtUtc.HasValue || ExpiresAtUtc.Value > utcNow)
            return BillingErrors.InvalidPaymentStateTransition;

        Status = PaymentStatus.Expired;

        AddDomainEvent(new PaymentExpiredDomainEvent(
            Id,
            UserId,
            Purpose,
            WalletId,
            WalletAmountUsed,
            utcNow));

        return Result.Success();
    }

    public Result MarkRefunded(DateTime utcNow)
    {
        if (Status != PaymentStatus.Succeeded)
            return BillingErrors.InvalidPaymentStateTransition;

        Status = PaymentStatus.Refunded;
        RefundedAtUtc = utcNow;

        var totalPaid = WalletAmountUsed + GatewayPayableAmount;
        AddDomainEvent(new PaymentRefundedDomainEvent(
            Id,
            UserId,
            Purpose,
            ReferenceEntityId,
            WalletId,
            totalPaid,
            Currency,
            utcNow));

        return Result.Success();
    }

    private static void ValidateCommonGuids(
        Guid idempotencyKey,
        Guid userId,
        Guid referenceEntityId,
        Guid? walletId,
        Guid? promoCodeId)
    {
        if (idempotencyKey == Guid.Empty)
            throw new ArgumentException("IdempotencyKey cannot be empty.", nameof(idempotencyKey));
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));
        if (referenceEntityId == Guid.Empty)
            throw new ArgumentException("ReferenceEntityId cannot be empty.", nameof(referenceEntityId));
        if (walletId.HasValue && walletId.Value == Guid.Empty)
            throw new ArgumentException("WalletId cannot be empty when provided.", nameof(walletId));
        if (promoCodeId.HasValue && promoCodeId.Value == Guid.Empty)
            throw new ArgumentException("PromoCodeId cannot be empty when provided.", nameof(promoCodeId));
    }
}