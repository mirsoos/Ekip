using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Events.Ekip;
using MassTransit;

namespace Ekip.Application.Consumers.Messaging;

public sealed class EkipCanceledSyncConversationConsumer(
    IMessagingRepository messagingRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<EkipCanceledDomainEvent>
{
    public async Task Consume(ConsumeContext<EkipCanceledDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var conversation = await messagingRepository.GetGroupConversationForUpdateByEkipIdAsync(message.EkipId, ct);
        if (conversation is null)
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var activeParticipants = await messagingRepository.GetActiveParticipantsAsync(conversation.Id, ct);
        foreach (var participant in activeParticipants)
        {
            participant.Deactivate(utcNow);
        }

        var msgKey = context.MessageId ?? Guid.CreateVersion7();
        var existingMsgId = await messagingRepository.GetMessageIdByIdempotencyKeyAsync(message.CreatorId, msgKey, ct);
        if (!existingMsgId.HasValue)
        {
            var systemMessageResult = ChatMessage.Create(
                idempotencyKey: msgKey,
                conversationId: conversation.Id,
                senderId: message.CreatorId,
                type: ChatMessageType.SystemEvent,
                utcNow: utcNow,
                contentText: $"Ekip was canceled: {message.Reason}");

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