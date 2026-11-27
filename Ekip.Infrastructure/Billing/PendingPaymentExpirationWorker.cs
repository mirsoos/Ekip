using Ekip.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ekip.Infrastructure.Billing;

internal sealed class PendingPaymentExpirationWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<PendingPaymentExpirationWorker> logger) : BackgroundService
{
    private const int BatchSize = 50;
    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SweepInterval);

        while (!stoppingToken.IsCancellationRequested &&
               await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await SweepAllExpiredAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error occurred while expiring pending payment transactions.");
            }
        }
    }

    private async Task SweepAllExpiredAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IPendingPaymentExpirationProcessor>();

            var expiredCount = await processor.ProcessExpiredBatchAsync(BatchSize, cancellationToken);
            if (expiredCount > 0)
            {
                logger.LogInformation(
                    "Expired {Count} pending payment transaction(s) and released locked funds/promo codes.",
                    expiredCount);
            }

            if (expiredCount < BatchSize)
                break;
        }
    }
}