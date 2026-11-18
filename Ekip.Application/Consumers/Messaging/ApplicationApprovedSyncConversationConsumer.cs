using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Events.EkipApplication;
using MassTransit;

namespace Ekip.Application.Consumers.Messaging;

public sealed class ApplicationApprovedSyncConversationConsumer(
    IEkipRepository ekipRepository,
    IMessagingRepository messagingRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<ApplicationApprovedDomainEvent>
{
    public async Task Consume(ConsumeContext<ApplicationApprovedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var conversation = await messagingRepository.GetGroupConversationForUpdateByEkipIdAsync(message.EkipId, ct);
        if (conversation is null)
        {
            var ekip = await ekipRepository.GetByIdAsync(message.EkipId, ct);
            if (ekip is null || ekip.LifecycleStatus == EkipLifecycleStatus.Canceled)
                return;

            throw new TimeoutException($"Group conversation for ekip '{message.EkipId}' is not ready yet.");
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var userIdsToAdd = new List<Guid>(message.PartySize) { message.ApplicantId };
        userIdsToAdd.AddRange(message.CompanionUserIds);

        foreach (var userId in userIdsToAdd)
        {
            var existingParticipant = await messagingRepository.GetParticipantAsync(conversation.Id, userId, ct);
            if (existingParticipant is not null)
            {
                existingParticipant.Reactivate(utcNow);
            }
            else
            {
                var newParticipantResult = ConversationParticipant.Create(conversation.Id, userId, utcNow);
                if (newParticipantResult.IsFailure)
                    throw new InvalidOperationException(newParticipantResult.Error.Message);

                messagingRepository.AddParticipant(newParticipantResult.Value);
            }
        }

        var msgKey = context.MessageId ?? Guid.CreateVersion7();
        var existingMsgId = await messagingRepository.GetMessageIdByIdempotencyKeyAsync(message.ApplicantId, msgKey, ct);
        if (!existingMsgId.HasValue)
        {
            var messageText = message.PartySize == 1
                ? "A new member joined the ekip."
                : $"{message.PartySize} new members joined the ekip.";

            var systemMessageResult = ChatMessage.Create(
                idempotencyKey: msgKey,
                conversationId: conversation.Id,
                senderId: message.ApplicantId,
                type: ChatMessageType.SystemEvent,
                utcNow: utcNow,
                contentText: messageText);

            if (systemMessageResult.IsFailure)
                throw new InvalidOperationException(systemMessageResult.Error.Message);

            var systemMessage = systemMessageResult.Value;
            messagingRepository.AddMessage(systemMessage);
            conversation.UpdateLastMessage(systemMessage.Id, systemMessage.GetPreviewText(), utcNow);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}