using Ekip.Application.DTOs.Media;
using Ekip.Application.Interfaces;

namespace Ekip.Infrastructure.ExternalChecks.Images;

public sealed class DeterministicImageNsfwScanner(NsfwModerationOptions options) : IImageNsfwScanner
{
    public NsfwThresholds Thresholds { get; } = new(options.ApproveThreshold, options.RejectThreshold);

    public Task<NsfwScanResult> ScanImageByUrlAsync(
        string presignedImageUrl,
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (storageKey.Contains("nsfw-fail", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new NsfwScanResult(
                IsSuccess: false,
                NsfwProbability: null,
                ErrorMessage: "Simulated AI image moderation failure."));
        }

        if (storageKey.Contains("nsfw-reject", StringComparison.OrdinalIgnoreCase))
        {
            var rejectScore = Math.Min(1m, options.RejectThreshold + 0.15m);
            return Task.FromResult(new NsfwScanResult(
                IsSuccess: true,
                NsfwProbability: decimal.Round(rejectScore, 4, MidpointRounding.AwayFromZero),
                ErrorMessage: null));
        }

        if (storageKey.Contains("nsfw-escalate", StringComparison.OrdinalIgnoreCase))
        {
            var escalateScore = (options.ApproveThreshold + options.RejectThreshold) / 2m;
            return Task.FromResult(new NsfwScanResult(
                IsSuccess: true,
                NsfwProbability: decimal.Round(escalateScore, 4, MidpointRounding.AwayFromZero),
                ErrorMessage: null));
        }

        var safeScore = Math.Max(0m, options.ApproveThreshold / 4m);
        return Task.FromResult(new NsfwScanResult(
            IsSuccess: true,
            NsfwProbability: decimal.Round(safeScore, 4, MidpointRounding.AwayFromZero),
            ErrorMessage: null));
    }
}