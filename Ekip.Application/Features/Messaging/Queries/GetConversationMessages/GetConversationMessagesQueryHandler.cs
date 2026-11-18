using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Messaging;
using Ekip.Application.Interfaces.Queries.Messaging;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Messaging.Queries.GetConversationMessages;
internal sealed class GetConversationMessagesQueryHandler(IMessagingQueries messagingQueries)
    : IQueryHandler<GetConversationMessagesQuery, CursorPagedResult<ChatMessageItemDto>>
{
    public async Task<Result<CursorPagedResult<ChatMessageItemDto>>> Handle(
        GetConversationMessagesQuery request,
        CancellationToken cancellationToken)
    {
        var result = await messagingQueries.GetMessagesAsync(
            request.ConversationId,
            request.ViewerUserId,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        return result is null
            ? MessagingErrors.ParticipantNotActive
            : result;
    }
}