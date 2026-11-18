using Ekip.Domain.Base;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Messaging;

public class ConversationParticipant : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public Guid ConversationId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? LastReadMessageId { get; private set; }
    public DateTime? LastReadAtUtc { get; private set; }
    public int UnreadCount { get; private set; }
    public bool IsMuted { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private ConversationParticipant() { }

    private ConversationParticipant(
        Guid conversationId,
        Guid userId,
        DateTime createdAtUtc)
    {
        ConversationId = conversationId;
        UserId = userId;
        UnreadCount = 0;
        IsMuted = false;
        IsActive = true;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<ConversationParticipant> Create(
        Guid conversationId,
        Guid userId,
        DateTime utcNow)
    {
        if (conversationId == Guid.Empty) throw new ArgumentException("ConversationId cannot be empty.", nameof(conversationId));
        if (userId == Guid.Empty) throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        return new ConversationParticipant(conversationId, userId, utcNow);
    }

    public Result IncrementUnread(DateTime utcNow)
    {
        if (!IsActive)
            return MessagingErrors.ParticipantNotActive;

        UnreadCount++;
        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public Result MarkAsRead(Guid lastReadMessageId, DateTime utcNow, int remainingUnreadCount = 0)
    {
        if (lastReadMessageId == Guid.Empty)
            throw new ArgumentException("LastReadMessageId cannot be empty.", nameof(lastReadMessageId));

        if (!IsActive)
            return MessagingErrors.ParticipantNotActive;

        if (LastReadMessageId.HasValue && lastReadMessageId.CompareTo(LastReadMessageId.Value) < 0)
            return Result.Success();

        LastReadMessageId = lastReadMessageId;
        LastReadAtUtc = utcNow;
        UnreadCount = Math.Max(0, remainingUnreadCount);
        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public Result SetMute(bool isMuted, DateTime utcNow)
    {
        if (!IsActive)
            return MessagingErrors.ParticipantNotActive;

        IsMuted = isMuted;
        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public void Deactivate(DateTime utcNow)
    {
        if (!IsActive)
            return;

        IsActive = false;
        UnreadCount = 0;
        UpdatedAtUtc = utcNow;
    }

    public void Reactivate(DateTime utcNow)
    {
        if (IsActive)
            return;

        IsActive = true;
        UpdatedAtUtc = utcNow;
    }
}