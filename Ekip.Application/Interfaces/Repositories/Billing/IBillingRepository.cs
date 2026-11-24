using Ekip.Domain.Entities.Billing;

namespace Ekip.Application.Interfaces.Repositories.Billing;

public interface IBillingRepository
{
    Task<UserWallet?> GetWalletByIdAsync(Guid walletId, CancellationToken cancellationToken = default);

    Task<UserWallet?> GetWalletByIdForUpdateAsync(Guid walletId, CancellationToken cancellationToken = default);

    Task<UserWallet?> GetWalletByUserAndCurrencyForUpdateAsync(
        Guid userId,
        string currency,
        CancellationToken cancellationToken = default);

    Task<bool> HasWalletForCurrencyAsync(
        Guid userId,
        string currency,
        CancellationToken cancellationToken = default);

    Task<bool> HasAnyWalletAsync(Guid userId, CancellationToken cancellationToken = default);

    Task ClearDefaultWalletForUserAsync(
        Guid userId,
        Guid? excludeWalletId,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    void AddWallet(UserWallet wallet);

    Task<bool> LedgerExistsByIdempotencyKeyAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken = default);

    void AddLedger(WalletLedger ledger);

    Task<PaymentTransaction?> GetPaymentByIdAsync(Guid paymentId, CancellationToken cancellationToken = default);

    Task<PaymentTransaction?> GetPaymentByIdForUpdateAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<PaymentTransaction?> GetPaymentByAuthorityForUpdateAsync(
        string authorityOrToken,
        CancellationToken cancellationToken = default);

    Task<PaymentTransaction?> GetPaymentByIdempotencyKeyAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentTransaction>> GetExpiredPendingPaymentsForUpdateSkipLockedAsync(
        DateTime utcNow,
        int batchSize,
        CancellationToken cancellationToken = default);

    void AddPayment(PaymentTransaction payment);
}