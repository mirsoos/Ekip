using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Events.Ekip;
using MassTransit;

namespace Ekip.Application.Consumers.Messaging;

public sealed class MemberKickedSyncConversationConsumer(
    IMessagingRepository messagingRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<MemberKickedDomainEvent>
{
    public async Task Consume(ConsumeContext<MemberKickedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var conversation = await messagingRepository.GetGroupConversationForUpdateByEkipIdAsync(message.EkipId, ct);
        if (conversation is null)
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var participant = await messagingRepository.GetParticipantAsync(conversation.Id, message.UserId, ct);
        if (participant is { IsActive: true })
        {
            participant.Deactivate(utcNow);

            var msgKey = context.MessageId ?? Guid.CreateVersion7();
            var existingMsgId = await messagingRepository.GetMessageIdByIdempotencyKeyAsync(message.KickedByUserId, msgKey, ct);
            if (!existingMsgId.HasValue)
            {
                var systemMessageResult = ChatMessage.Create(
                    idempotencyKey: msgKey,
                    conversationId: conversation.Id,
                    senderId: message.KickedByUserId,
                    type: ChatMessageType.SystemEvent,
                    utcNow: utcNow,
                    contentText: $"A member was removed from the ekip: {message.Reason}");

                if (systemMessageResult.IsSuccess)
                {
                    var systemMessage = systemMessageResult.Value;
                    messagingRepository.AddMessage(systemMessage);
                    conversation.UpdateLastMessage(systemMessage.Id, systemMessage.GetPreviewText(), utcNow);
                }
            }

            await unitOfWork.SaveChangesAsync(ct);
        }
    }
}