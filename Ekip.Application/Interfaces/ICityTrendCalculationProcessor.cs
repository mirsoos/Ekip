namespace Ekip.Application.Interfaces;

public interface ICityTrendCalculationProcessor
{
    Task<int> RecalculateCityTrendsAsync(
        Guid cityId,
        CancellationToken cancellationToken = default);

    Task<int> FlushSearchBufferAndRecalculateAllAsync(
        CancellationToken cancellationToken = default);
}