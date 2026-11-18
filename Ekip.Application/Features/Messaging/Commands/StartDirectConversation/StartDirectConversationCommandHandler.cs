using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Messaging.Commands.StartDirectConversation;

internal sealed class StartDirectConversationCommandHandler(
    IMessagingRepository messagingRepository,
    IUserRelationRepository userRelationRepository,
    IUserRepository userRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<StartDirectConversationCommand, Guid>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result<Guid>> Handle(
        StartDirectConversationCommand request,
        CancellationToken cancellationToken)
    {
        var targetProfile = await userRepository.GetProfileByUserIdAsync(request.TargetUserId, cancellationToken);
        if (targetProfile is null)
            return UserErrors.UserNotFound;

        var lockKey = RedisSchemaKey.DirectConversationLock(request.RequesterId, request.TargetUserId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        try
        {
            var relation = await userRelationRepository.GetRelationBetweenUsersAsync(
                request.RequesterId,
                request.TargetUserId,
                cancellationToken);

            if (relation is { Status: UserRelationStatus.Blocked })
                return MessagingErrors.DirectChatBlocked;

            var existingConversation = await messagingRepository.GetDirectConversationAsync(
                request.RequesterId,
                request.TargetUserId,
                cancellationToken);

            if (existingConversation is not null)
                return existingConversation.Id;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var conversationResult = Conversation.CreateDirect(request.RequesterId, request.TargetUserId, utcNow);
            if (conversationResult.IsFailure)
                return conversationResult.Error;

            var conversation = conversationResult.Value;

            var participantOneResult = ConversationParticipant.Create(conversation.Id, request.RequesterId, utcNow);
            if (participantOneResult.IsFailure)
                return participantOneResult.Error;

            var participantTwoResult = ConversationParticipant.Create(conversation.Id, request.TargetUserId, utcNow);
            if (participantTwoResult.IsFailure)
                return participantTwoResult.Error;

            messagingRepository.AddConversation(conversation);
            messagingRepository.AddParticipant(participantOneResult.Value);
            messagingRepository.AddParticipant(participantTwoResult.Value);

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return conversation.Id;
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}