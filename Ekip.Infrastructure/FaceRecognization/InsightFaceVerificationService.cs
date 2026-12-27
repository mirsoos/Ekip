using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ekip.Infrastructure.FaceRecognization;

internal sealed class InsightFaceVerificationService(
    InsightFaceEngine engine,
    IObjectStorageService objectStorage,
    IOptions<FaceVerificationOptions> optionsAccessor,
    ILogger<InsightFaceVerificationService> logger) : IFaceVerificationService
{
    private readonly FaceVerificationOptions _options = optionsAccessor.Value;

    public int CooldownSeconds => _options.CooldownSeconds;

    public async Task<FaceVerificationComparisonResult> VerifyFacesAsync(
        StorageBucketKind referenceBucket,
        string referenceStorageKey,
        StorageBucketKind selfieBucket,
        string selfieStorageKey,
        bool checkLiveness,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var referenceBytesTask = objectStorage.GetObjectBytesAsync(referenceBucket, referenceStorageKey, cancellationToken);
            var selfieBytesTask = objectStorage.GetObjectBytesAsync(selfieBucket, selfieStorageKey, cancellationToken);

            await Task.WhenAll(referenceBytesTask, selfieBytesTask);

            var referenceBytes = referenceBytesTask.Result;
            var selfieBytes = selfieBytesTask.Result;

            if (referenceBytes is null || referenceBytes.Length == 0)
            {
                return new FaceVerificationComparisonResult(
                    IsSuccess: false,
                    IsMatch: false,
                    SimilarityScore: 0m,
                    LivenessScore: null,
                    FailureReason: null,
                    ErrorMessage: "Reference face image was not found in storage.");
            }

            if (selfieBytes is null || selfieBytes.Length == 0)
            {
                return new FaceVerificationComparisonResult(
                    IsSuccess: false,
                    IsMatch: false,
                    SimilarityScore: 0m,
                    LivenessScore: null,
                    FailureReason: null,
                    ErrorMessage: "Selfie image was not found in storage.");
            }

            var refResult = engine.AnalyzeFace(referenceBytes, checkLiveness: false, requireSingleFace: true);
            if (!refResult.Success || refResult.Embedding is null)
            {
                return new FaceVerificationComparisonResult(
                    IsSuccess: true,
                    IsMatch: false,
                    SimilarityScore: 0m,
                    LivenessScore: null,
                    FailureReason: refResult.FailureReason ?? "Could not extract face from profile avatar.",
                    ErrorMessage: null);
            }

            var selfieResult = engine.AnalyzeFace(
                selfieBytes,
                checkLiveness: checkLiveness && _options.EnableLiveness,
                requireSingleFace: true);

            decimal? livenessDecimal = selfieResult.LivenessScore.HasValue
                ? (decimal)Math.Clamp(selfieResult.LivenessScore.Value, 0d, 1d)
                : null;

            if (!selfieResult.Success || selfieResult.Embedding is null)
            {
                return new FaceVerificationComparisonResult(
                    IsSuccess: true,
                    IsMatch: false,
                    SimilarityScore: 0m,
                    LivenessScore: livenessDecimal,
                    FailureReason: selfieResult.FailureReason ?? "Could not extract face from selfie.",
                    ErrorMessage: null);
            }

            if (checkLiveness && _options.EnableLiveness &&
                (!selfieResult.LivenessScore.HasValue || selfieResult.LivenessScore.Value < _options.LivenessThreshold))
            {
                return new FaceVerificationComparisonResult(
                    IsSuccess: true,
                    IsMatch: false,
                    SimilarityScore: 0m,
                    LivenessScore: livenessDecimal,
                    FailureReason: "Liveness check failed; please capture a live photo.",
                    ErrorMessage: null);
            }

            var similarity = InsightFaceEngine.CosineSimilarity(refResult.Embedding, selfieResult.Embedding);
            var similarityDecimal = (decimal)Math.Clamp(similarity, 0d, 1d);
            var isMatch = similarity >= _options.SimilarityThreshold;

            return new FaceVerificationComparisonResult(
                IsSuccess: true,
                IsMatch: isMatch,
                SimilarityScore: similarityDecimal,
                LivenessScore: livenessDecimal,
                FailureReason: isMatch ? null : "Faces did not match.",
                ErrorMessage: null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "InsightFace verification failed for keys '{RefKey}' and '{SelfieKey}'.", referenceStorageKey, selfieStorageKey);
            return new FaceVerificationComparisonResult(
                IsSuccess: false,
                IsMatch: false,
                SimilarityScore: 0m,
                LivenessScore: null,
                FailureReason: null,
                ErrorMessage: $"Face engine failure: {ex.GetType().Name}.");
        }
    }
}