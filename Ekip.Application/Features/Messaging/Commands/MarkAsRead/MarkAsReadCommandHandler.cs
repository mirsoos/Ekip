using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Messaging.Commands.MarkAsRead;

internal sealed class MarkAsReadCommandHandler(
    IMessagingRepository messagingRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<MarkAsReadCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(10);

    public async Task<Result> Handle(
        MarkAsReadCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.MarkAsReadLock(request.ConversationId, request.UserId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<Result>(async ct =>
            {
                var participant = await messagingRepository.GetParticipantForUpdateAsync(
                    request.ConversationId,
                    request.UserId,
                    ct);

                if (participant is null || !participant.IsActive)
                    return MessagingErrors.ParticipantNotActive;

                var message = await messagingRepository.GetMessageByIdAsync(request.LastReadMessageId, ct);
                if (message is null || message.ConversationId != request.ConversationId)
                    return MessagingErrors.MessageNotFound;

                var remainingUnread = await messagingRepository.CountUnreadMessagesAfterAsync(
                    request.ConversationId,
                    request.UserId,
                    request.LastReadMessageId,
                    ct);

                var utcNow = timeProvider.GetUtcNow().UtcDateTime;
                var markResult = participant.MarkAsRead(request.LastReadMessageId, utcNow, remainingUnread);
                if (markResult.IsFailure)
                    return markResult.Error;

                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success();
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}