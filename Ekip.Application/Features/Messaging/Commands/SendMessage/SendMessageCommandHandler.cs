using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Realtime;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.Ekip;
using Ekip.Domain.ValueObjects.Messaging;
using Microsoft.Extensions.Logging;

namespace Ekip.Application.Features.Messaging.Commands.SendMessage;

internal sealed class SendMessageCommandHandler(
    IMessagingRepository messagingRepository,
    IUserRelationRepository userRelationRepository,
    IIdempotencyService idempotencyService,
    IRealtimeNotifier realtimeNotifier,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<SendMessageCommandHandler> logger) : ICommandHandler<SendMessageCommand, Guid>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ResultCacheTtl = TimeSpan.FromMinutes(10);

    public async Task<Result<Guid>> Handle(
        SendMessageCommand request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.SendMessageIdempotency(request.SenderId, request.IdempotencyKey);
        var cached = await idempotencyService.GetCachedResultAsync(cacheKey, cancellationToken);
        if (Guid.TryParseExact(cached, "D", out var existingMessageId))
            return existingMessageId;

        var lockKey = RedisSchemaKey.SendMessageLock(request.SenderId, request.IdempotencyKey);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        Result<(Guid MessageId, string PreviewText, DateTime CreatedAtUtc, List<Guid> ParticipantIds, bool WasDuplicate)> txResult;
        try
        {
            txResult = await unitOfWork.ExecuteInTransactionAsync<Result<(Guid, string, DateTime, List<Guid>, bool)>>(async ct =>
            {
                var dbExistingId = await messagingRepository.GetMessageIdByIdempotencyKeyAsync(
                    request.SenderId,
                    request.IdempotencyKey,
                    ct);

                if (dbExistingId.HasValue)
                    return (dbExistingId.Value, string.Empty, DateTime.MinValue, [], true);

                var conversation = await messagingRepository.GetConversationForUpdateAsync(request.ConversationId, ct);
                if (conversation is null)
                    return MessagingErrors.ConversationNotFound;

                if (!await messagingRepository.IsParticipantActiveAsync(conversation.Id, request.SenderId, ct))
                    return MessagingErrors.ParticipantNotActive;

                if (conversation.ConversationType == ConversationType.Direct &&
                    conversation.ParticipantOneId.HasValue &&
                    conversation.ParticipantTwoId.HasValue)
                {
                    var relation = await userRelationRepository.GetRelationBetweenUsersAsync(
                        conversation.ParticipantOneId.Value,
                        conversation.ParticipantTwoId.Value,
                        ct);

                    if (relation is { Status: UserRelationStatus.Blocked })
                        return MessagingErrors.DirectChatBlocked;
                }

                if (request.ReplyToMessageId.HasValue)
                {
                    var replyMsg = await messagingRepository.GetMessageByIdAsync(request.ReplyToMessageId.Value, ct);
                    if (replyMsg is null || replyMsg.ConversationId != conversation.Id || replyMsg.IsDeleted)
                        return MessagingErrors.MessageNotFound;
                }

                ChatAttachment? attachmentVo = null;
                if (request.Attachment is { } att)
                {
                    var attResult = ChatAttachment.Create(
                        att.AssetId,
                        att.FileName,
                        att.MimeType,
                        att.FileSizeBytes,
                        att.DurationSeconds,
                        att.Width,
                        att.Height);

                    if (attResult.IsFailure)
                        return attResult.Error;

                    attachmentVo = attResult.Value;
                }

                GeoLocation? locationVo = null;
                if (request.Location is { } loc)
                {
                    var locResult = GeoLocation.Create(loc.Latitude, loc.Longitude);
                    if (locResult.IsFailure)
                        return locResult.Error;

                    locationVo = locResult.Value;
                }

                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                var messageResult = ChatMessage.Create(
                    idempotencyKey: request.IdempotencyKey,
                    conversationId: conversation.Id,
                    senderId: request.SenderId,
                    type: request.Type,
                    utcNow: utcNow,
                    contentText: request.ContentText,
                    attachment: attachmentVo,
                    location: locationVo,
                    referencedEntityId: request.ReferencedEntityId,
                    replyToMessageId: request.ReplyToMessageId);

                if (messageResult.IsFailure)
                    return messageResult.Error;

                var message = messageResult.Value;
                messagingRepository.AddMessage(message);

                var preview = message.GetPreviewText();
                conversation.UpdateLastMessage(message.Id, preview, utcNow);

                await unitOfWork.SaveChangesAsync(ct);

                await messagingRepository.IncrementUnreadCountForOtherParticipantsAsync(
                    conversation.Id,
                    request.SenderId,
                    utcNow,
                    ct);

                var participantIds = await messagingRepository.GetActiveParticipantUserIdsAsync(conversation.Id, ct);
                return (message.Id, preview, utcNow, participantIds, false);
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }

        if (txResult.IsFailure)
            return txResult.Error;

        var (messageId, previewText, createdAtUtc, participants, wasDuplicate) = txResult.Value;

        await idempotencyService.SetCachedResultAsync(
            cacheKey,
            messageId.ToString("D"),
            ResultCacheTtl,
            cancellationToken);

        if (!wasDuplicate && participants.Count > 0)
        {
            try
            {
                await realtimeNotifier.NotifyNewChatMessageAsync(
                    new RealtimeChatMessagePayload(
                        request.ConversationId,
                        messageId,
                        request.SenderId,
                        previewText,
                        createdAtUtc),
                    participants,
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "Failed to broadcast realtime chat message '{MessageId}' in conversation '{ConversationId}'.",
                    messageId,
                    request.ConversationId);
            }
        }

        return messageId;
    }
}