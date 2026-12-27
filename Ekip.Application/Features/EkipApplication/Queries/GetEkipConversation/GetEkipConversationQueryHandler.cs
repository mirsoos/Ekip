using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Messaging;
using Ekip.Application.Interfaces.Queries.Messaging;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Messaging.Queries.GetEkipConversation;

internal sealed class GetEkipConversationQueryHandler(
    IMessagingQueries messagingQueries) : IQueryHandler<GetEkipConversationQuery, ConversationListItemDto>
{
    public async Task<Result<ConversationListItemDto>> Handle(
        GetEkipConversationQuery request,
        CancellationToken cancellationToken)
    {
        var (exists, isActiveParticipant, conversation) = await messagingQueries.GetEkipConversationAsync(
            request.EkipId,
            request.ViewerUserId,
            cancellationToken);

        if (!exists)
            return MessagingErrors.ConversationNotFound;

        if (!isActiveParticipant || conversation is null)
            return MessagingErrors.ParticipantNotActive;

        return conversation;
    }
}