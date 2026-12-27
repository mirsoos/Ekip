using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.User;
public sealed record FaceVerificationAttemptDto(
    Guid AttemptId,
    Guid AvatarAssetId,
    Guid SelfieAssetId,
    bool IsAvatarReVerification,
    FaceVerificationStatus Status,
    decimal? SimilarityScore,
    decimal? LivenessScore,
    string? FailureReason,
    DateTime CreatedAtUtc,
    DateTime? ProcessedAtUtc);