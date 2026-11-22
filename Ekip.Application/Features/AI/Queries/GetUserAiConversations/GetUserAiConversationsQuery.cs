using Ekip.Application.Contracts;
using Ekip.Application.DTOs.AI;

namespace Ekip.Application.Features.AI.Queries.GetUserAiConversations;

public sealed record GetUserAiConversationsQuery(
    Guid UserId,
    string? Cursor,
    int PageSize = 20) : IQuery<CursorPagedResult<AiConversationSummaryDto>>;