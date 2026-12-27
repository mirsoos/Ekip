
namespace Ekip.Application.DTOs.User;
public sealed record FaceVerificationComparisonResult(
    bool IsSuccess,
    bool IsMatch,
    decimal SimilarityScore,
    decimal? LivenessScore,
    string? FailureReason,
    string? ErrorMessage);