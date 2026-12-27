using Ekip.Domain.Base;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Events.User;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.User;

public class FaceVerificationAttempt : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public const int MaxFailureReasonLength = 500;

    public Guid UserId { get; private set; }
    public Guid AvatarAssetId { get; private set; }
    public Guid SelfieAssetId { get; private set; }
    public bool IsAvatarReVerification { get; private set; }
    public decimal? SimilarityScore { get; private set; }
    public decimal? LivenessScore { get; private set; }
    public FaceVerificationStatus Status { get; private set; } = FaceVerificationStatus.Pending;
    public string? FailureReason { get; private set; }
    public DateTime? ProcessedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private FaceVerificationAttempt() { }

    private FaceVerificationAttempt(
        Guid userId,
        Guid avatarAssetId,
        Guid selfieAssetId,
        bool isAvatarReVerification)
    {
        UserId = userId;
        AvatarAssetId = avatarAssetId;
        SelfieAssetId = selfieAssetId;
        IsAvatarReVerification = isAvatarReVerification;
        Status = FaceVerificationStatus.Pending;
    }

    public static FaceVerificationAttempt Create(
        Guid userId,
        Guid avatarAssetId,
        Guid selfieAssetId,
        bool isAvatarReVerification,
        DateTime utcNow)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));
        if (avatarAssetId == Guid.Empty)
            throw new ArgumentException("AvatarAssetId cannot be empty.", nameof(avatarAssetId));
        if (selfieAssetId == Guid.Empty)
            throw new ArgumentException("SelfieAssetId cannot be empty.", nameof(selfieAssetId));

        var attempt = new FaceVerificationAttempt(userId, avatarAssetId, selfieAssetId, isAvatarReVerification);
        attempt.AddDomainEvent(new FaceVerificationRequestedDomainEvent(
            attempt.Id,
            userId,
            avatarAssetId,
            selfieAssetId,
            isAvatarReVerification,
            utcNow));

        return attempt;
    }

    public Result Approve(decimal similarityScore, decimal? livenessScore, DateTime utcNow)
    {
        if (Status != FaceVerificationStatus.Pending)
            return UserErrors.InvalidRelationTransition;

        SimilarityScore = ClampRound(similarityScore);
        LivenessScore = livenessScore.HasValue ? ClampRound(livenessScore.Value) : null;
        Status = FaceVerificationStatus.Approved;
        FailureReason = null;
        ProcessedAtUtc = utcNow;

        return Result.Success();
    }

    public Result Reject(decimal similarityScore, decimal? livenessScore, string reason, DateTime utcNow)
    {
        if (Status != FaceVerificationStatus.Pending)
            return UserErrors.InvalidRelationTransition;

        SimilarityScore = ClampRound(similarityScore);
        LivenessScore = livenessScore.HasValue ? ClampRound(livenessScore.Value) : null;
        Status = FaceVerificationStatus.Rejected;
        FailureReason = NormalizeReason(reason);
        ProcessedAtUtc = utcNow;

        return Result.Success();
    }

    public Result MarkFailed(string reason, DateTime utcNow)
    {
        if (Status != FaceVerificationStatus.Pending)
            return UserErrors.InvalidRelationTransition;

        Status = FaceVerificationStatus.Failed;
        FailureReason = NormalizeReason(reason);
        ProcessedAtUtc = utcNow;

        return Result.Success();
    }

    private static decimal ClampRound(decimal score) =>
        decimal.Round(Math.Clamp(score, 0m, 1m), 4, MidpointRounding.AwayFromZero);

    private static string NormalizeReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return "Verification failed.";

        var trimmed = reason.Trim();
        return trimmed.Length <= MaxFailureReasonLength
            ? trimmed
            : trimmed[..MaxFailureReasonLength];
    }
}