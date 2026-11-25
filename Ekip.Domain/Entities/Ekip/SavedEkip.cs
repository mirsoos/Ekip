using Ekip.Domain.Base;

namespace Ekip.Domain.Entities.Ekip;

public class SavedEkip : BaseEntity, IAggregateRoot, ICreatedAuditable
{
    public Guid UserId { get; private set; }
    public Guid EkipId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private SavedEkip() { }

    private SavedEkip(Guid userId, Guid ekipId, DateTime createdAtUtc)
    {
        UserId = userId;
        EkipId = ekipId;
        CreatedAtUtc = createdAtUtc;
    }

    public static SavedEkip Create(Guid userId, Guid ekipId, DateTime utcNow)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        if (ekipId == Guid.Empty)
            throw new ArgumentException("EkipId cannot be empty.", nameof(ekipId));

        return new SavedEkip(userId, ekipId, utcNow);
    }
}