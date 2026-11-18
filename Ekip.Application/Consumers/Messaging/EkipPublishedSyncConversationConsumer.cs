using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Events.Ekip;
using MassTransit;

namespace Ekip.Application.Consumers.Messaging;

public sealed class EkipPublishedSyncConversationConsumer(
    IEkipRepository ekipRepository,
    IMessagingRepository messagingRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<EkipPublishedDomainEvent>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task Consume(ConsumeContext<EkipPublishedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var lockKey = RedisSchemaKey.GroupConversationLock(message.EkipId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, ct))
            throw new TimeoutException($"Lock busy for creating group conversation for ekip '{message.EkipId}'.");

        try
        {
            if (await messagingRepository.ExistsGroupConversationAsync(message.EkipId, ct))
                return;

            var ekip = await ekipRepository.GetByIdAsync(message.EkipId, ct);
            if (ekip is null || ekip.LifecycleStatus == EkipLifecycleStatus.Canceled)
                return;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var conversationResult = Conversation.CreateGroup(ekip.Id, utcNow);
            if (conversationResult.IsFailure)
                throw new InvalidOperationException(conversationResult.Error.Message);

            var conversation = conversationResult.Value;
            messagingRepository.AddConversation(conversation);

            var hostParticipantResult = ConversationParticipant.Create(conversation.Id, ekip.CreatorId, utcNow);
            if (hostParticipantResult.IsFailure)
                throw new InvalidOperationException(hostParticipantResult.Error.Message);

            messagingRepository.AddParticipant(hostParticipantResult.Value);

            foreach (var companion in ekip.HostCompanions.Where(c => c.CompanionStatus == HostCompanionStatus.Accepted))
            {
                var companionParticipantResult = ConversationParticipant.Create(conversation.Id, companion.CompanionUserId, utcNow);
                if (companionParticipantResult.IsFailure)
                    throw new InvalidOperationException(companionParticipantResult.Error.Message);

                messagingRepository.AddParticipant(companionParticipantResult.Value);
            }

            var systemMessageResult = ChatMessage.Create(
                idempotencyKey: context.MessageId ?? Guid.CreateVersion7(),
                conversationId: conversation.Id,
                senderId: ekip.CreatorId,
                type: ChatMessageType.SystemEvent,
                utcNow: utcNow,
                contentText: $"Ekip group chat created for '{ekip.Title}'.");

            if (systemMessageResult.IsFailure)
                throw new InvalidOperationException(systemMessageResult.Error.Message);

            var systemMessage = systemMessageResult.Value;
            messagingRepository.AddMessage(systemMessage);
            conversation.UpdateLastMessage(systemMessage.Id, systemMessage.GetPreviewText(), utcNow);

            await unitOfWork.SaveChangesAsync(ct);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}