using Ekip.Application.Contracts;
using Ekip.Application.DTOs.AI;

namespace Ekip.Application.Features.AI.Queries.GetAiConversationMessages;

public sealed record GetAiConversationMessagesQuery(
    Guid UserId,
    Guid ConversationId,
    string? Cursor,
    int PageSize = 20) : IQuery<CursorPagedResult<AiMessageDto>>;