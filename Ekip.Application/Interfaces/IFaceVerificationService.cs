using Ekip.Application.DTOs.User;

namespace Ekip.Application.Interfaces;

public interface IFaceVerificationService
{
    int CooldownSeconds { get; }

    Task<FaceVerificationComparisonResult> VerifyFacesAsync(
        StorageBucketKind referenceBucket,
        string referenceStorageKey,
        StorageBucketKind selfieBucket,
        string selfieStorageKey,
        bool checkLiveness,
        CancellationToken cancellationToken = default);
}