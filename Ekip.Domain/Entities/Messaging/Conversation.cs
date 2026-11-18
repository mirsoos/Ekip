using Ekip.Domain.Base;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Events.Messaging;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.Messaging;

namespace Ekip.Domain.Entities.Messaging;

public class Conversation : BaseEntity, IAggregateRoot, IAuditableEntity, ISoftDeletable
{
    public const int MaxPreviewLength = 200;

    public ConversationType ConversationType { get; private set; }
    public Guid? EkipId { get; private set; }
    public Guid? ParticipantOneId { get; private set; }
    public Guid? ParticipantTwoId { get; private set; }
    public ChatTheme? Theme { get; private set; }
    public Guid? LastMessageId { get; private set; }
    public string? LastMessagePreview { get; private set; }
    public DateTime? LastMessageAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }

    private Conversation() { }

    private Conversation(
        ConversationType conversationType,
        Guid? ekipId,
        Guid? participantOneId,
        Guid? participantTwoId,
        DateTime createdAtUtc)
    {
        ConversationType = conversationType;
        EkipId = ekipId;
        ParticipantOneId = participantOneId;
        ParticipantTwoId = participantTwoId;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<Conversation> CreateDirect(Guid userAId, Guid userBId, DateTime utcNow)
    {
        if (userAId == Guid.Empty) throw new ArgumentException("UserAId cannot be empty.", nameof(userAId));
        if (userBId == Guid.Empty) throw new ArgumentException("UserBId cannot be empty.", nameof(userBId));

        if (userAId == userBId)
            return MessagingErrors.CannotChatWithSelf;

        var (firstId, secondId) = userAId.CompareTo(userBId) < 0
            ? (userAId, userBId)
            : (userBId, userAId);

        var conversation = new Conversation(
            ConversationType.Direct,
            ekipId: null,
            participantOneId: firstId,
            participantTwoId: secondId,
            createdAtUtc: utcNow);

        conversation.AddDomainEvent(new ConversationCreatedDomainEvent(
            conversation.Id,
            conversation.ConversationType,
             null,
            firstId,
            secondId,
            utcNow));

        return conversation;
    }

    public static Result<Conversation> CreateGroup(Guid ekipId, DateTime utcNow)
    {
        if (ekipId == Guid.Empty) throw new ArgumentException("EkipId cannot be empty.", nameof(ekipId));

        var conversation = new Conversation(
            ConversationType.Group,
            ekipId: ekipId,
            participantOneId: null,
            participantTwoId: null,
            createdAtUtc: utcNow);

        conversation.AddDomainEvent(new ConversationCreatedDomainEvent(
            conversation.Id,
            conversation.ConversationType,
            ekipId,
            null,
            null,
            utcNow));

        return conversation;
    }

    public void UpdateLastMessage(Guid messageId, string preview, DateTime messageCreatedAtUtc)
    {
        if (messageId == Guid.Empty) throw new ArgumentException("MessageId cannot be empty.", nameof(messageId));

        if (LastMessageAtUtc.HasValue && messageCreatedAtUtc < LastMessageAtUtc.Value)
            return;

        var normalizedPreview = string.IsNullOrWhiteSpace(preview)
            ? string.Empty
            : preview.Trim();

        if (normalizedPreview.Length > MaxPreviewLength)
        {
            normalizedPreview = normalizedPreview[..MaxPreviewLength];
        }

        LastMessageId = messageId;
        LastMessagePreview = normalizedPreview;
        LastMessageAtUtc = messageCreatedAtUtc;
        UpdatedAtUtc = messageCreatedAtUtc;
    }

    public void RefreshLastMessagePreview(Guid messageId, string preview, DateTime utcNow)
    {
        if (messageId == Guid.Empty) throw new ArgumentException("MessageId cannot be empty.", nameof(messageId));

        if (LastMessageId != messageId)
            return;

        var normalizedPreview = string.IsNullOrWhiteSpace(preview)
            ? string.Empty
            : preview.Trim();

        if (normalizedPreview.Length > MaxPreviewLength)
        {
            normalizedPreview = normalizedPreview[..MaxPreviewLength];
        }

        LastMessagePreview = normalizedPreview;
        UpdatedAtUtc = utcNow;
    }

    public void ChangeTheme(ChatTheme? theme, DateTime utcNow)
    {
        Theme = theme;
        UpdatedAtUtc = utcNow;
    }
}