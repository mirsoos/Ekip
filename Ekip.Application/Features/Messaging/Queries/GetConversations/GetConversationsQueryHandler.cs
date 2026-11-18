using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Messaging;
using Ekip.Application.Interfaces.Queries.Messaging;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Messaging.Queries.GetConversations;
internal sealed class GetConversationsQueryHandler(IMessagingQueries messagingQueries)
    : IQueryHandler<GetConversationsQuery, CursorPagedResult<ConversationListItemDto>>
{
    public async Task<Result<CursorPagedResult<ConversationListItemDto>>> Handle(
        GetConversationsQuery request,
        CancellationToken cancellationToken)
    {
        var result = await messagingQueries.GetConversationsAsync(
            request.UserId,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        return result;
    }
}