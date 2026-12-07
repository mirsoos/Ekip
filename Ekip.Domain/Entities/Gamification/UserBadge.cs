using Ekip.Domain.Base;

namespace Ekip.Domain.Entities.Gamification;

public class UserBadge : BaseEntity, IAggregateRoot
{
    public Guid UserId { get; private set; }
    public Guid BadgeId { get; private set; }
    public DateTime UnlockedAtUtc { get; private set; }
    public Guid? SourceReferenceId { get; private set; }

    private UserBadge() { }

    private UserBadge(Guid userId, Guid badgeId, DateTime unlockedAtUtc, Guid? sourceReferenceId)
    {
        UserId = userId;
        BadgeId = badgeId;
        UnlockedAtUtc = unlockedAtUtc;
        SourceReferenceId = sourceReferenceId;
    }

    public static UserBadge Unlock(
        Guid userId,
        Guid badgeId,
        DateTime utcNow,
        Guid? sourceReferenceId = null)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));
        if (badgeId == Guid.Empty)
            throw new ArgumentException("BadgeId cannot be empty.", nameof(badgeId));

        return new UserBadge(userId, badgeId, utcNow, sourceReferenceId);
    }
}
