using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Billing;
using Ekip.Application.Interfaces.Repositories.Discount;

namespace Ekip.Application.Services.Billing;

internal sealed class PendingPaymentExpirationProcessor(
    IBillingRepository billingRepository,
    IPromoCodeRepository promoCodeRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IPendingPaymentExpirationProcessor
{
    public Task<int> ProcessExpiredBatchAsync(
        int batchSize = 50,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var expiredPayments = await billingRepository.GetExpiredPendingPaymentsForUpdateSkipLockedAsync(
                utcNow,
                batchSize,
                ct);

            if (expiredPayments.Count == 0)
                return 0;

            var processedCount = 0;

            // Deterministic wallet lock ordering prevents cross-transaction deadlocks
            foreach (var payment in expiredPayments.OrderBy(p => p.WalletId))
            {
                var expireResult = payment.MarkExpired(utcNow);
                if (expireResult.IsFailure)
                    continue;

                if (payment.WalletAmountUsed > 0m && payment.WalletId.HasValue)
                {
                    var wallet = await billingRepository.GetWalletByIdForUpdateAsync(
                        payment.WalletId.Value,
                        ct);

                    if (wallet is not null)
                    {
                        var releaseResult = wallet.ReleaseLockedFunds(payment.WalletAmountUsed);
                        if (releaseResult.IsFailure)
                            throw new InvalidOperationException(
                                $"Failed to release locked balance for expired payment {payment.Id:D}: {releaseResult.Error.Code}");
                    }
                }

                if (payment.PromoCodeId.HasValue)
                {
                    await promoCodeRepository.ReleaseAtomicallyAsync(
                        payment.PromoCodeId.Value,
                        utcNow,
                        ct);
                }

                processedCount++;
            }

            if (processedCount > 0)
                await unitOfWork.SaveChangesAsync(ct);

            return processedCount;
        }, cancellationToken);
    }
}