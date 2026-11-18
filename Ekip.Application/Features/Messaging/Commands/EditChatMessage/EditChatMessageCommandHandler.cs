using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Messaging.Commands.EditChatMessage;

internal sealed class EditChatMessageCommandHandler(
    IMessagingRepository messagingRepository,
    IUserRelationRepository userRelationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<EditChatMessageCommand>
{
    public async Task<Result> Handle(
        EditChatMessageCommand request,
        CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteInTransactionAsync<Result>(async ct =>
        {
            var message = await messagingRepository.GetMessageByIdAsync(request.MessageId, ct);
            if (message is null || message.IsDeleted)
                return MessagingErrors.MessageNotFound;

            if (!await messagingRepository.IsParticipantActiveAsync(message.ConversationId, request.EditorUserId, ct))
                return MessagingErrors.ParticipantNotActive;

            var conversation = await messagingRepository.GetConversationByIdAsync(message.ConversationId, ct);
            if (conversation is null)
                return MessagingErrors.ConversationNotFound;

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

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var editResult = message.EditContent(request.EditorUserId, request.NewContentText, utcNow);
            if (editResult.IsFailure)
                return editResult.Error;

            if (conversation.LastMessageId == message.Id)
            {
                var lockedConversation = await messagingRepository.GetConversationForUpdateAsync(conversation.Id, ct);
                lockedConversation?.RefreshLastMessagePreview(message.Id, message.GetPreviewText(), utcNow);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}