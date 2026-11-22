using Ekip.Application.Contracts;
using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces.Queries.AI;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.AI.Queries.GetUserAiConversations;

internal sealed class GetUserAiConversationsQueryHandler(
    IAiQueries aiQueries) : IQueryHandler<GetUserAiConversationsQuery, CursorPagedResult<AiConversationSummaryDto>>
{
    public async Task<Result<CursorPagedResult<AiConversationSummaryDto>>> Handle(
        GetUserAiConversationsQuery request,
        CancellationToken cancellationToken)
    {
        var pageSize = Math.Clamp(request.PageSize, 1, 50);

        var result = await aiQueries.GetUserConversationsAsync(
            request.UserId,
            request.Cursor,
            pageSize,
            cancellationToken);

        return result;
    }
}