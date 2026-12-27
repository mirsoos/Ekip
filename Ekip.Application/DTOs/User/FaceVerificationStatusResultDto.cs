namespace Ekip.Application.DTOs.User;
public sealed record FaceVerificationStatusResultDto(
    bool IsFaceVerified,
    Guid? VerifiedFaceAssetId,
    FaceVerificationAttemptDto? LatestAttempt);