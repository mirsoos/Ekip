using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Messaging;

namespace Ekip.Application.Features.Messaging.Queries.GetConversationMessages;

public sealed record GetConversationMessagesQuery(
    Guid ConversationId,
    Guid ViewerUserId,
    string? Cursor = null,
    int PageSize = 30) : IQuery<CursorPagedResult<ChatMessageItemDto>>;