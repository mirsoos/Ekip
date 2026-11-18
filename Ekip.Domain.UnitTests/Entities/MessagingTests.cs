using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Events.Messaging;
using Ekip.Domain.Results;
using Ekip.Domain.UnitTests.Helpers;
using Ekip.Domain.ValueObjects.Ekip;
using Ekip.Domain.ValueObjects.Messaging;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class MessagingTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 14, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ChatAttachment_And_ChatTheme_Should_Enforce_All_Boundaries_And_Aggregate_Errors()
    {
        ResultAssert.Failure(ChatTheme.Create(Guid.Empty, UtcNow), MessagingErrors.InvalidThemeAssetId);
        var theme = ResultAssert.Success(ChatTheme.Create(Guid.CreateVersion7(), UtcNow));
        Assert.Equal(UtcNow, theme.SetAtUtc);

        // Exact lower & upper valid boundaries for ChatAttachment
        var minAttachment = ResultAssert.Success(ChatAttachment.Create(
            Guid.CreateVersion7(), " a ", " IMAGE/JPEG ", 1, durationSeconds: 1, width: 1, height: 1));
        Assert.Equal("a", minAttachment.FileName);
        Assert.Equal("image/jpeg", minAttachment.MimeType);
        Assert.Equal(1, minAttachment.FileSizeBytes);

        var maxAttachment = ResultAssert.Success(ChatAttachment.Create(
            Guid.CreateVersion7(), new string('f', 255), "video/mp4", ChatAttachment.MaxFileSizeBytes));
        Assert.Equal(255, maxAttachment.FileName.Length);
        Assert.Equal(ChatAttachment.MaxFileSizeBytes, maxAttachment.FileSizeBytes);

        // Individual boundary failures
        var assetId = Guid.CreateVersion7();
        ResultAssert.Failure(
            ChatAttachment.Create(assetId, new string('f', 256), "image/png", 100),
            MessagingErrors.InvalidAttachmentFileName);
        ResultAssert.Failure(
            ChatAttachment.Create(assetId, "file.png", "invalidmime", 100),
            MessagingErrors.InvalidAttachmentMimeType);
        ResultAssert.Failure(
            ChatAttachment.Create(assetId, "file.png", "image/png", 0),
            MessagingErrors.InvalidAttachmentFileSize);
        ResultAssert.Failure(
            ChatAttachment.Create(assetId, "file.png", "image/png", ChatAttachment.MaxFileSizeBytes + 1),
            MessagingErrors.InvalidAttachmentFileSize);
        ResultAssert.Failure(
            ChatAttachment.Create(assetId, "file.png", "image/png", 100, durationSeconds: 0),
            MessagingErrors.InvalidAttachmentDimensions);
        ResultAssert.Failure(
            ChatAttachment.Create(assetId, "file.png", "image/png", 100, width: -1),
            MessagingErrors.InvalidAttachmentDimensions);
        ResultAssert.Failure(
            ChatAttachment.Create(assetId, "file.png", "image/png", 100, height: 0),
            MessagingErrors.InvalidAttachmentDimensions);

        // Aggregate all 5 errors
        var allInvalid = ChatAttachment.Create(Guid.Empty, "  ", "ab", -5, durationSeconds: 0);
        var validationError = Assert.IsType<ValidationError>(allInvalid.Error);
        Assert.Equal(5, validationError.Errors.Length);
    }

    [Fact]
    public void Conversation_CreateDirect_Should_Reject_SelfChat_And_Canonically_Order_Participants()
    {
        var userA = Guid.Parse("01900000-0000-7000-8000-000000000001");
        var userB = Guid.Parse("01900000-0000-7000-8000-000000000099");

        Assert.Throws<ArgumentException>(() => Conversation.CreateDirect(Guid.Empty, userB, UtcNow));
        Assert.Throws<ArgumentException>(() => Conversation.CreateDirect(userA, Guid.Empty, UtcNow));
        Assert.Throws<ArgumentException>(() => Conversation.CreateGroup(Guid.Empty, UtcNow));

        ResultAssert.Failure(Conversation.CreateDirect(userA, userA, UtcNow), MessagingErrors.CannotChatWithSelf);

        var forward = ResultAssert.Success(Conversation.CreateDirect(userA, userB, UtcNow));
        var reverse = ResultAssert.Success(Conversation.CreateDirect(userB, userA, UtcNow));

        Assert.Equal(ConversationType.Direct, forward.ConversationType);
        Assert.Equal(userA, forward.ParticipantOneId);
        Assert.Equal(userB, forward.ParticipantTwoId);
        Assert.Equal(forward.ParticipantOneId, reverse.ParticipantOneId);
        Assert.Equal(forward.ParticipantTwoId, reverse.ParticipantTwoId);
        ResultAssert.HasDomainEvent<ConversationCreatedDomainEvent>(forward);
    }

    [Fact]
    public void Conversation_CreateGroup_UpdateLastMessage_And_ChangeTheme_Should_Enforce_Ordering_And_Truncation()
    {
        var ekipId = Guid.CreateVersion7();
        var group = ResultAssert.Success(Conversation.CreateGroup(ekipId, UtcNow));

        Assert.Equal(ConversationType.Group, group.ConversationType);
        Assert.Equal(ekipId, group.EkipId);
        Assert.Null(group.ParticipantOneId);
        Assert.Null(group.ParticipantTwoId);

        Assert.Throws<ArgumentException>(() => group.UpdateLastMessage(Guid.Empty, "Hi", UtcNow));

        var msg1Id = Guid.CreateVersion7();
        var msg1Time = UtcNow.AddMinutes(10);
        var longPreview = new string('x', 250);

        group.UpdateLastMessage(msg1Id, longPreview, msg1Time);
        Assert.Equal(msg1Id, group.LastMessageId);
        Assert.Equal(Conversation.MaxPreviewLength, group.LastMessagePreview!.Length);
        Assert.Equal(msg1Time, group.LastMessageAtUtc);

        // Older message timestamp => ignored (does not overwrite newer preview)
        group.UpdateLastMessage(Guid.CreateVersion7(), "Stale message", msg1Time.AddSeconds(-1));
        Assert.Equal(msg1Id, group.LastMessageId);

// Newer message timestamp => updates
        var msg2Id = Guid.CreateVersion7();
        group.UpdateLastMessage(msg2Id, "  Latest message  ", msg1Time.AddSeconds(1));
        Assert.Equal(msg2Id, group.LastMessageId);
        Assert.Equal("Latest message", group.LastMessagePreview);

        // RefreshLastMessagePreview updates preview only for current LastMessageId without changing LastMessageAtUtc
        var editTime = msg1Time.AddHours(5);
        group.RefreshLastMessagePreview(msg1Id, "Ignored stale id", editTime);
        Assert.Equal("Latest message", group.LastMessagePreview);
        Assert.Equal(msg1Time.AddSeconds(1), group.LastMessageAtUtc);

        group.RefreshLastMessagePreview(msg2Id, "  Edited latest message  ", editTime);
        Assert.Equal("Edited latest message", group.LastMessagePreview);
        Assert.Equal(msg1Time.AddSeconds(1), group.LastMessageAtUtc);

        group.UpdateLastMessage(msg2Id, "  Latest message  ", msg1Time.AddSeconds(1));
        Assert.Equal(msg2Id, group.LastMessageId);
        Assert.Equal("Latest message", group.LastMessagePreview);

        var theme = ResultAssert.Success(ChatTheme.Create(Guid.CreateVersion7(), UtcNow));
        group.ChangeTheme(theme, msg1Time.AddMinutes(1));
        Assert.Equal(theme, group.Theme);
    }

    [Fact]
    public void ConversationParticipant_Lifecycle_Unread_Read_Mute_And_Deactivation_Should_Work()
    {
        var id = Guid.CreateVersion7();
        Assert.Throws<ArgumentException>(() => ConversationParticipant.Create(Guid.Empty, id, UtcNow));
        Assert.Throws<ArgumentException>(() => ConversationParticipant.Create(id, Guid.Empty, UtcNow));

        var participant = ResultAssert.Success(ConversationParticipant.Create(id, Guid.CreateVersion7(), UtcNow));
        Assert.True(participant.IsActive);
        Assert.Equal(0, participant.UnreadCount);

        ResultAssert.Success(participant.IncrementUnread(UtcNow.AddMinutes(1)));
        ResultAssert.Success(participant.IncrementUnread(UtcNow.AddMinutes(2)));
        Assert.Equal(2, participant.UnreadCount);

        ResultAssert.Success(participant.SetMute(true, UtcNow.AddMinutes(3)));
        Assert.True(participant.IsMuted);

        Assert.Throws<ArgumentException>(() => participant.MarkAsRead(Guid.Empty, UtcNow));
        var readMsgId = Guid.CreateVersion7();
        ResultAssert.Success(participant.MarkAsRead(readMsgId, UtcNow.AddMinutes(4)));
        // Monotonic MarkAsRead: older UUIDv7 cannot regress read pointer
        var olderMsgId = Guid.Parse("01800000-0000-7000-8000-000000000001");
        ResultAssert.Success(participant.MarkAsRead(olderMsgId, UtcNow.AddMinutes(4).AddSeconds(10), remainingUnreadCount: 5));
        Assert.Equal(readMsgId, participant.LastReadMessageId);
        Assert.Equal(0, participant.UnreadCount);
        Assert.Equal(0, participant.UnreadCount);
        Assert.Equal(readMsgId, participant.LastReadMessageId);

        // Deactivate resets unread count and blocks active actions
        ResultAssert.Success(participant.IncrementUnread(UtcNow.AddMinutes(5)));
        participant.Deactivate(UtcNow.AddMinutes(6));
        Assert.False(participant.IsActive);
        Assert.Equal(0, participant.UnreadCount);

        ResultAssert.Failure(participant.IncrementUnread(UtcNow.AddMinutes(7)), MessagingErrors.ParticipantNotActive);
        ResultAssert.Failure(participant.MarkAsRead(Guid.CreateVersion7(), UtcNow.AddMinutes(7)), MessagingErrors.ParticipantNotActive);
        ResultAssert.Failure(participant.SetMute(false, UtcNow.AddMinutes(7)), MessagingErrors.ParticipantNotActive);

        participant.Reactivate(UtcNow.AddMinutes(8));
        Assert.True(participant.IsActive);
        ResultAssert.Success(participant.IncrementUnread(UtcNow.AddMinutes(9)));
        Assert.Equal(1, participant.UnreadCount);
    }

    [Fact]
    public void ChatMessage_Create_Should_Validate_Polymorphic_Rules_Across_All_Types()
    {
        var convId = Guid.CreateVersion7();
        var senderId = Guid.CreateVersion7();
        var attachment = ResultAssert.Success(ChatAttachment.Create(Guid.CreateVersion7(), "pic.jpg", "image/jpeg", 1024));
        var location = ResultAssert.Success(GeoLocation.Create(35.6892, 51.3890));
        var refId = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() =>
            ChatMessage.Create(Guid.Empty, convId, senderId, ChatMessageType.Text, UtcNow, "Hi"));
        Assert.Throws<ArgumentException>(() =>
            ChatMessage.Create(Guid.CreateVersion7(), Guid.Empty, senderId, ChatMessageType.Text, UtcNow, "Hi"));
        Assert.Throws<ArgumentException>(() =>
            ChatMessage.Create(Guid.CreateVersion7(), convId, Guid.Empty, ChatMessageType.Text, UtcNow, "Hi"));

        ResultAssert.Failure(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, (ChatMessageType)99, UtcNow, "Hi"),
            MessagingErrors.InvalidMessageType);

        ResultAssert.Failure(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.Text, UtcNow, "Hi", replyToMessageId: Guid.Empty),
            MessagingErrors.InvalidReplyMessageId);

        // Text validation
        ResultAssert.Failure(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.Text, UtcNow, "   "),
            MessagingErrors.InvalidMessageContent);
        ResultAssert.Failure(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.Text, UtcNow, new string('a', 4001)),
            MessagingErrors.InvalidMessageContent);
        ResultAssert.Failure(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.Text, UtcNow, "Hi", attachment: attachment),
            MessagingErrors.AttachmentNotAllowedForMessageType);
        ResultAssert.Failure(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.Text, UtcNow, "Hi", location: location),
            MessagingErrors.LocationNotAllowedForMessageType);
        ResultAssert.Failure(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.Text, UtcNow, "Hi", referencedEntityId: refId),
            MessagingErrors.ReferencedEntityNotAllowed);

        // Media validation
        ResultAssert.Failure(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.Image, UtcNow),
            MessagingErrors.AttachmentRequiredForMediaMessage);
        var imageMsg = ResultAssert.Success(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.Image, UtcNow, attachment: attachment));
        Assert.Equal("[Image]", imageMsg.GetPreviewText());

        // Location validation
        ResultAssert.Failure(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.Location, UtcNow),
            MessagingErrors.LocationRequiredForLocationMessage);
        var locMsg = ResultAssert.Success(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.Location, UtcNow, location: location));
        Assert.Equal("[Location]", locMsg.GetPreviewText());

        // SharedEkip / Poll validation
        ResultAssert.Failure(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.SharedEkip, UtcNow, referencedEntityId: Guid.Empty),
            MessagingErrors.ReferencedEntityRequired);
        var sharedMsg = ResultAssert.Success(
            ChatMessage.Create(Guid.CreateVersion7(), convId, senderId, ChatMessageType.SharedEkip, UtcNow, referencedEntityId: refId));
        Assert.Equal("[Shared Ekip]", sharedMsg.GetPreviewText());
    }

    [Fact]
    public void ChatMessage_Edit_Pin_Unpin_And_SoftDelete_Should_Enforce_Permissions_And_State()
    {
        var convId = Guid.CreateVersion7();
        var senderId = Guid.CreateVersion7();
        var otherUserId = Guid.CreateVersion7();

        var msg = ResultAssert.Success(ChatMessage.Create(
            Guid.CreateVersion7(), convId, senderId, ChatMessageType.Text, UtcNow, "  Initial text  "));

        Assert.Equal("Initial text", msg.ContentText);
        ResultAssert.HasDomainEvent<ChatMessageSentDomainEvent>(msg);

        Assert.Throws<ArgumentException>(() => msg.EditContent(Guid.Empty, "New", UtcNow));
        ResultAssert.Failure(msg.EditContent(otherUserId, "Hacked", UtcNow), MessagingErrors.UnauthorizedMessageEdit);
        ResultAssert.Failure(msg.EditContent(senderId, "   ", UtcNow), MessagingErrors.InvalidMessageContent);

        ResultAssert.Success(msg.EditContent(senderId, "  Updated text  ", UtcNow.AddMinutes(1)));
        Assert.Equal("Updated text", msg.ContentText);
        Assert.True(msg.IsEdited);
        ResultAssert.HasDomainEvent<ChatMessageEditedDomainEvent>(msg);

        // Location message cannot be edited
        var locMsg = ResultAssert.Success(ChatMessage.Create(
            Guid.CreateVersion7(), convId, senderId, ChatMessageType.Location, UtcNow,
            location: ResultAssert.Success(GeoLocation.Create(35.0, 51.0))));
        ResultAssert.Failure(locMsg.EditContent(senderId, "Cannot edit", UtcNow), MessagingErrors.MessageTypeNotEditable);

        // Pin & Unpin
        ResultAssert.Success(msg.Pin(UtcNow.AddMinutes(2)));
        Assert.True(msg.IsPinned);
        ResultAssert.Success(msg.Unpin(UtcNow.AddMinutes(3)));
        Assert.False(msg.IsPinned);
        ResultAssert.Success(msg.Pin(UtcNow.AddMinutes(4)));

        // SoftDelete permissions & terminal state
        Assert.Throws<ArgumentException>(() => msg.SoftDelete(Guid.Empty, UtcNow));
        ResultAssert.Failure(msg.SoftDelete(otherUserId, UtcNow.AddMinutes(5), canDeleteOthers: false), MessagingErrors.UnauthorizedMessageDelete);

        ResultAssert.Success(msg.SoftDelete(otherUserId, UtcNow.AddMinutes(5), canDeleteOthers: true));
        Assert.True(msg.IsDeleted);
        Assert.False(msg.IsPinned);
        ResultAssert.HasDomainEvent<ChatMessageDeletedDomainEvent>(msg);

        ResultAssert.Failure(msg.EditContent(senderId, "After delete", UtcNow.AddMinutes(6)), MessagingErrors.MessageAlreadyDeleted);
        ResultAssert.Failure(msg.Pin(UtcNow.AddMinutes(6)), MessagingErrors.MessageAlreadyDeleted);
        ResultAssert.Failure(msg.Unpin(UtcNow.AddMinutes(6)), MessagingErrors.MessageAlreadyDeleted);
        ResultAssert.Failure(msg.SoftDelete(senderId, UtcNow.AddMinutes(6)), MessagingErrors.MessageAlreadyDeleted);
    }
}