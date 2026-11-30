namespace Ekip.Application.Interfaces;

public sealed record NsfwThresholds(
    decimal ApproveThreshold,
    decimal RejectThreshold);

public sealed record NsfwScanResult(
    bool IsSuccess,
    decimal? NsfwProbability,
    string? ErrorMessage);

public interface IImageNsfwScanner
{
    NsfwThresholds Thresholds { get; }

    Task<NsfwScanResult> ScanImageByUrlAsync(
        string presignedImageUrl,
        string storageKey,
        CancellationToken cancellationToken = default);
}