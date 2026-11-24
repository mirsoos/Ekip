using Ekip.Domain.Entities.Billing;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Events.Billing;
using Ekip.Domain.UnitTests.Helpers;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class BillingTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void UserWallet_Lifecycle_Locking_Capture_Release_And_Deactivation_Should_Enforce_Invariants()
    {
        var userId = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() => UserWallet.Create(Guid.Empty, "IRR", UtcNow));

        ResultAssert.Failure(UserWallet.Create(userId, "IR", UtcNow), BillingErrors.InvalidCurrency);
        ResultAssert.Failure(UserWallet.Create(userId, "IRR", UtcNow, label: new string('a', 61)), BillingErrors.InvalidWalletLabel);

        var wallet = ResultAssert.Success(UserWallet.Create(userId, " irr ", UtcNow, "  Main Wallet  ", isDefault: true));
        Assert.Equal("IRR", wallet.Currency);
        Assert.Equal("Main Wallet", wallet.Label);
        Assert.True(wallet.IsDefault);
        Assert.True(wallet.IsActive);
        Assert.Equal(0m, wallet.Balance);
        Assert.Equal(0m, wallet.AvailableBalance);

        // Credit & lock funds
        ResultAssert.Failure(wallet.Credit(0m, WalletTransactionType.DirectTopUp, UtcNow), BillingErrors.InvalidAmount);
        ResultAssert.Success(wallet.Credit(100_000m, WalletTransactionType.DirectTopUp, UtcNow));
        Assert.Equal(100_000m, wallet.Balance);
        Assert.Equal(100_000m, wallet.AvailableBalance);
        ResultAssert.HasDomainEvent<WalletBalanceChangedDomainEvent>(wallet);

        // Cannot deactivate non-zero wallet
        ResultAssert.Failure(wallet.Deactivate(), BillingErrors.WalletHasNonZeroBalance);

        // Lock 40k for hybrid payment -> AvailableBalance becomes 60k
        ResultAssert.Success(wallet.LockFunds(40_000m));
        Assert.Equal(100_000m, wallet.Balance);
        Assert.Equal(40_000m, wallet.LockedBalance);
        Assert.Equal(60_000m, wallet.AvailableBalance);

        // Double-spending attempt > AvailableBalance must fail
        ResultAssert.Failure(wallet.LockFunds(60_001m), BillingErrors.InsufficientAvailableBalance);
        ResultAssert.Failure(wallet.DebitDirectly(60_001m, WalletTransactionType.PurchaseDeduction, UtcNow), BillingErrors.InsufficientAvailableBalance);

        // Release 10k and capture remaining 30k
        ResultAssert.Success(wallet.ReleaseLockedFunds(10_000m));
        Assert.Equal(30_000m, wallet.LockedBalance);
        Assert.Equal(70_000m, wallet.AvailableBalance);

        ResultAssert.Success(wallet.CaptureLockedFunds(30_000m, WalletTransactionType.PurchaseDeduction, UtcNow.AddMinutes(1)));
        Assert.Equal(70_000m, wallet.Balance);
        Assert.Equal(0m, wallet.LockedBalance);
        Assert.Equal(70_000m, wallet.AvailableBalance);

        // Drain remaining 70k -> now Deactivate succeeds, and operations fail while inactive
        ResultAssert.Success(wallet.DebitDirectly(70_000m, WalletTransactionType.PurchaseDeduction, UtcNow.AddMinutes(2)));
        ResultAssert.Success(wallet.Deactivate());
        Assert.False(wallet.IsActive);
        Assert.False(wallet.IsDefault);

        ResultAssert.Failure(wallet.Credit(10m, WalletTransactionType.DirectTopUp, UtcNow), BillingErrors.WalletNotActive);

        // Reactivate
        wallet.Activate();
        Assert.True(wallet.IsActive);
    }

    [Fact]
    public void WalletLedger_Create_Should_Enforce_Guards_And_Boundaries()
    {
        var key = Guid.CreateVersion7();
        var walletId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() => WalletLedger.Create(Guid.Empty, walletId, userId, WalletTransactionType.DirectTopUp, 10m, 10m, "USD", UtcNow));
        Assert.Throws<ArgumentException>(() => WalletLedger.Create(key, Guid.Empty, userId, WalletTransactionType.DirectTopUp, 10m, 10m, "USD", UtcNow));
        Assert.Throws<ArgumentException>(() => WalletLedger.Create(key, walletId, Guid.Empty, WalletTransactionType.DirectTopUp, 10m, 10m, "USD", UtcNow));

        ResultAssert.Failure(
            WalletLedger.Create(key, walletId, userId, WalletTransactionType.DirectTopUp, 0m, 10m, "USD", UtcNow),
            BillingErrors.InvalidAmount);

        ResultAssert.Failure(
            WalletLedger.Create(key, walletId, userId, WalletTransactionType.DirectTopUp, 10m, -1m, "USD", UtcNow),
            BillingErrors.InvalidAmount);

        ResultAssert.Failure(
            WalletLedger.Create(key, walletId, userId, WalletTransactionType.DirectTopUp, 10m, 10m, "USD", UtcNow, description: new string('x', 501)),
            BillingErrors.InvalidDescription);

        var ledger = ResultAssert.Success(
            WalletLedger.Create(key, walletId, userId, WalletTransactionType.DirectTopUp, 25.5m, 125.5m, "usd", UtcNow, description: "  TopUp  "));

        Assert.Equal("USD", ledger.Currency);
        Assert.Equal(25.5m, ledger.AmountDelta);
        Assert.Equal(125.5m, ledger.BalanceAfter);
        Assert.Equal("TopUp", ledger.Description);
    }

    [Fact]
    public void PaymentTransaction_Instant_Pending_Verify_Expire_And_Refund_Should_Enforce_StateMachine()
    {
        var userId = Guid.CreateVersion7();
        var walletId = Guid.CreateVersion7();
        var planId = Guid.CreateVersion7();

        // Instant succeeded (100% wallet)
        var instant = ResultAssert.Success(PaymentTransaction.CreateInstantSucceeded(
            Guid.CreateVersion7(), userId, PaymentPurpose.SubscriptionPurchase, planId,
            baseAmount: 100m, discountAmount: 20m, walletAmountUsed: 80m, currency: "USD",
            utcNow: UtcNow, walletId: walletId));

        Assert.Equal(PaymentStatus.Succeeded, instant.Status);
        Assert.Equal(0m, instant.GatewayPayableAmount);
        ResultAssert.HasDomainEvent<PaymentSucceededDomainEvent>(instant);

        // Refund instant payment -> Succeeded -> Refunded
        ResultAssert.Success(instant.MarkRefunded(UtcNow.AddHours(1)));
        Assert.Equal(PaymentStatus.Refunded, instant.Status);
        var refundEv = ResultAssert.HasDomainEvent<PaymentRefundedDomainEvent>(instant);
        Assert.Equal(80m, refundEv.RefundedAmount);

        // Terminal state rejects second refund
        ResultAssert.Failure(instant.MarkRefunded(UtcNow.AddHours(2)), BillingErrors.InvalidPaymentStateTransition);

        // Pending gateway validation & expiration
        ResultAssert.Failure(
            PaymentTransaction.CreatePendingGateway(
                Guid.CreateVersion7(), userId, PaymentPurpose.SubscriptionPurchase, planId,
                100m, 0m, 0m, "USD", PaymentGateway.InternalWallet, "AUTH_1", UtcNow.AddMinutes(10), UtcNow),
            BillingErrors.InvalidPaymentGateway);

        var pending = ResultAssert.Success(PaymentTransaction.CreatePendingGateway(
            Guid.CreateVersion7(), userId, PaymentPurpose.SubscriptionPurchase, planId,
            100m, 0m, 40m, "USD", PaymentGateway.Stripe, "STRIPE_AUTH_1", UtcNow.AddMinutes(10), UtcNow, walletId: walletId));

        Assert.Equal(60m, pending.GatewayPayableAmount);
        Assert.False(pending.IsExpiredAt(UtcNow.AddMinutes(9)));
        Assert.True(pending.IsExpiredAt(UtcNow.AddMinutes(10)));

        // Cannot mark expired before deadline
        ResultAssert.Failure(pending.MarkExpired(UtcNow.AddMinutes(9)), BillingErrors.InvalidPaymentStateTransition);

        // Expire at deadline
        ResultAssert.Success(pending.MarkExpired(UtcNow.AddMinutes(10)));
        Assert.Equal(PaymentStatus.Expired, pending.Status);
        ResultAssert.HasDomainEvent<PaymentExpiredDomainEvent>(pending);

        // Cannot succeed after expiration
        ResultAssert.Failure(pending.MarkSucceeded("REF_1", UtcNow.AddMinutes(11)), BillingErrors.InvalidPaymentStateTransition);
    }
}