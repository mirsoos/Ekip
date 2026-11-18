using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Messaging.Commands.DeleteChatMessage;

internal sealed class DeleteChatMessageCommandHandler(
    IMessagingRepository messagingRepository,
    IEkipRepository ekipRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<DeleteChatMessageCommand>
{
    public async Task<Result> Handle(
        DeleteChatMessageCommand request,
        CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteInTransactionAsync<Result>(async ct =>
        {
            var message = await messagingRepository.GetMessageByIdAsync(request.MessageId, ct);
            if (message is null || message.IsDeleted)
                return MessagingErrors.MessageNotFound;

            var conversation = await messagingRepository.GetConversationByIdAsync(message.ConversationId, ct);
            if (conversation is null)
                return MessagingErrors.ConversationNotFound;

            var canDeleteOthers = false;
            if (conversation.ConversationType == ConversationType.Group && conversation.EkipId.HasValue)
            {
                var ekip = await ekipRepository.GetByIdAsync(conversation.EkipId.Value, ct);
                canDeleteOthers = ekip is not null && ekip.CreatorId == request.ActorUserId;
            }

            if (!canDeleteOthers &&
                !await messagingRepository.IsParticipantActiveAsync(conversation.Id, request.ActorUserId, ct))
            {
                return MessagingErrors.ParticipantNotActive;
            }

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var deleteResult = message.SoftDelete(request.ActorUserId, utcNow, canDeleteOthers);
            if (deleteResult.IsFailure)
                return deleteResult.Error;

            if (conversation.LastMessageId == message.Id)
            {
                var lockedConversation = await messagingRepository.GetConversationForUpdateAsync(conversation.Id, ct);
                lockedConversation?.RefreshLastMessagePreview(message.Id, "[Message deleted]", utcNow);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}