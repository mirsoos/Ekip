using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Microsoft.Extensions.Options;

namespace Ekip.Infrastructure.FaceRecognization;

internal sealed class DeterministicFaceVerificationService(
    IOptions<FaceVerificationOptions> optionsAccessor) : IFaceVerificationService
{
    private readonly FaceVerificationOptions _options = optionsAccessor.Value;

    public int CooldownSeconds => _options.CooldownSeconds;

    public Task<FaceVerificationComparisonResult> VerifyFacesAsync(
        StorageBucketKind referenceBucket,
        string referenceStorageKey,
        StorageBucketKind selfieBucket,
        string selfieStorageKey,
        bool checkLiveness,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (selfieStorageKey.Contains("face-fail", StringComparison.OrdinalIgnoreCase) ||
            referenceStorageKey.Contains("face-fail", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new FaceVerificationComparisonResult(
                IsSuccess: false,
                IsMatch: false,
                SimilarityScore: 0m,
                LivenessScore: null,
                FailureReason: null,
                ErrorMessage: "Simulated face engine error."));
        }

        if (checkLiveness &&
            selfieStorageKey.Contains("face-spoof", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new FaceVerificationComparisonResult(
                IsSuccess: true,
                IsMatch: false,
                SimilarityScore: 0m,
                LivenessScore: 0.12m,
                FailureReason: "Liveness check failed; please capture a live photo.",
                ErrorMessage: null));
        }

        if (selfieStorageKey.Contains("face-mismatch", StringComparison.OrdinalIgnoreCase) ||
            referenceStorageKey.Contains("face-mismatch", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new FaceVerificationComparisonResult(
                IsSuccess: true,
                IsMatch: false,
                SimilarityScore: 0.21m,
                LivenessScore: checkLiveness ? 0.96m : null,
                FailureReason: "Faces did not match.",
                ErrorMessage: null));
        }

        return Task.FromResult(new FaceVerificationComparisonResult(
            IsSuccess: true,
            IsMatch: true,
            SimilarityScore: 0.89m,
            LivenessScore: checkLiveness ? 0.96m : null,
            FailureReason: null,
            ErrorMessage: null));
    }
}