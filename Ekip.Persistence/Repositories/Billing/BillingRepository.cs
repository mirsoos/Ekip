using Ekip.Application.Interfaces.Repositories.Billing;
using Ekip.Domain.Entities.Billing;
using Ekip.Domain.Enums.Billing;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Billing;

internal sealed class BillingRepository(EkipDbContext dbContext) : IBillingRepository
{
    public Task<UserWallet?> GetWalletByIdAsync(
        Guid walletId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.UserWallets
            .FirstOrDefaultAsync(w => w.Id == walletId, cancellationToken);
    }

    public async Task<UserWallet?> GetWalletByIdForUpdateAsync(
        Guid walletId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM user_wallet WHERE id = {walletId} FOR UPDATE",
            cancellationToken);

        return await dbContext.UserWallets
            .FirstOrDefaultAsync(w => w.Id == walletId, cancellationToken);
    }

    public async Task<UserWallet?> GetWalletByUserAndCurrencyForUpdateAsync(
        Guid userId,
        string currency,
        CancellationToken cancellationToken = default)
    {
        var normalizedCurrency = currency.Trim().ToUpperInvariant();

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM user_wallet WHERE user_id = {userId} AND currency = {normalizedCurrency} FOR UPDATE",
            cancellationToken);

        return await dbContext.UserWallets
            .FirstOrDefaultAsync(w => w.UserId == userId && w.Currency == normalizedCurrency, cancellationToken);
    }

    public Task<bool> HasWalletForCurrencyAsync(
        Guid userId,
        string currency,
        CancellationToken cancellationToken = default)
    {
        var normalizedCurrency = currency.Trim().ToUpperInvariant();
        return dbContext.UserWallets
            .AsNoTracking()
            .AnyAsync(w => w.UserId == userId && w.Currency == normalizedCurrency, cancellationToken);
    }

    public Task<bool> HasAnyWalletAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return dbContext.UserWallets
            .AsNoTracking()
            .AnyAsync(w => w.UserId == userId, cancellationToken);
    }

    public async Task ClearDefaultWalletForUserAsync(
        Guid userId,
        Guid? excludeWalletId,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.UserWallets
            .Where(w => w.UserId == userId && w.IsDefault);

        if (excludeWalletId.HasValue)
            query = query.Where(w => w.Id != excludeWalletId.Value);

        await query.ExecuteUpdateAsync(setters => setters
            .SetProperty(w => w.IsDefault, false)
            .SetProperty(w => w.UpdatedAtUtc, utcNow),
            cancellationToken);
    }

    public void AddWallet(UserWallet wallet)
    {
        dbContext.UserWallets.Add(wallet);
    }

    public Task<bool> LedgerExistsByIdempotencyKeyAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        return dbContext.WalletLedgers
            .AsNoTracking()
            .AnyAsync(l => l.IdempotencyKey == idempotencyKey, cancellationToken);
    }

    public void AddLedger(WalletLedger ledger)
    {
        dbContext.WalletLedgers.Add(ledger);
    }

    public Task<PaymentTransaction?> GetPaymentByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.PaymentTransactions
            .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);
    }

    public async Task<PaymentTransaction?> GetPaymentByIdForUpdateAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM payment_transaction WHERE id = {paymentId} FOR UPDATE",
            cancellationToken);

        return await dbContext.PaymentTransactions
            .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);
    }

    public async Task<PaymentTransaction?> GetPaymentByAuthorityForUpdateAsync(
        string authorityOrToken,
        CancellationToken cancellationToken = default)
    {
        var normalized = authorityOrToken.Trim();

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM payment_transaction WHERE authority_or_token = {normalized} FOR UPDATE",
            cancellationToken);

        return await dbContext.PaymentTransactions
            .FirstOrDefaultAsync(p => p.AuthorityOrToken == normalized, cancellationToken);
    }

    public Task<PaymentTransaction?> GetPaymentByIdempotencyKeyAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        return dbContext.PaymentTransactions
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.IdempotencyKey == idempotencyKey, cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentTransaction>> GetExpiredPendingPaymentsForUpdateSkipLockedAsync(
        DateTime utcNow,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        var pendingStatus = (int)PaymentStatus.Pending;

        var lockedIds = await dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT id AS "Value"
                FROM payment_transaction
                WHERE status = {pendingStatus}
                  AND expires_at_utc IS NOT NULL
                  AND expires_at_utc <= {utcNow}
                ORDER BY expires_at_utc ASC
                LIMIT {batchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        if (lockedIds.Count == 0)
            return [];

        return await dbContext.PaymentTransactions
            .Where(p => lockedIds.Contains(p.Id))
            .ToListAsync(cancellationToken);
    }

    public void AddPayment(PaymentTransaction payment)
    {
        dbContext.PaymentTransactions.Add(payment);
    }
}