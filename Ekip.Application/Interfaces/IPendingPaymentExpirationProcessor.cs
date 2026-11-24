namespace Ekip.Application.Interfaces;

public interface IPendingPaymentExpirationProcessor
{
    Task<int> ProcessExpiredBatchAsync(
        int batchSize = 50,
        CancellationToken cancellationToken = default);
}