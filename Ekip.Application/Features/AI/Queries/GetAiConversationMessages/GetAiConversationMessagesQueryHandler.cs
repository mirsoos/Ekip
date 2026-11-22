using Ekip.Application.Contracts;
using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces.Queries.AI;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.AI.Queries.GetAiConversationMessages;

internal sealed class GetAiConversationMessagesQueryHandler(
    IAiQueries aiQueries) : IQueryHandler<GetAiConversationMessagesQuery, CursorPagedResult<AiMessageDto>>
{
    public async Task<Result<CursorPagedResult<AiMessageDto>>> Handle(
        GetAiConversationMessagesQuery request,
        CancellationToken cancellationToken)
    {
        var access = await aiQueries.GetConversationAccessAsync(request.ConversationId, cancellationToken);
        if (access is null)
            return AiErrors.ConversationNotFound;

        if (access.UserId != request.UserId)
            return AiErrors.ConversationAccessDenied;

        var pageSize = Math.Clamp(request.PageSize, 1, 50);

        var result = await aiQueries.GetConversationMessagesAsync(
            request.ConversationId,
            request.Cursor,
            pageSize,
            cancellationToken);

        return result;
    }
}