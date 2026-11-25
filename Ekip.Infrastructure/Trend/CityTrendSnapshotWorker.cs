using Ekip.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ekip.Infrastructure.Trend;

internal sealed class CityTrendSnapshotWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<CityTrendSnapshotWorker> logger) : BackgroundService
{
    private static readonly TimeSpan RecalculationInterval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(RecalculationInterval);

        while (!stoppingToken.IsCancellationRequested &&
               await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<ICityTrendCalculationProcessor>();

                var count = await processor.FlushSearchBufferAndRecalculateAllAsync(stoppingToken);
                if (count > 0)
                {
                    logger.LogInformation("Recalculated {Count} city trend snapshot entries.", count);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error occurred while recalculating city trend snapshots.");
            }
        }
    }
}