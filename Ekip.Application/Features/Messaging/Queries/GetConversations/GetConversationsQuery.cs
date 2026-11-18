using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Messaging;

namespace Ekip.Application.Features.Messaging.Queries.GetConversations;

public sealed record GetConversationsQuery(
    Guid UserId,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<ConversationListItemDto>>;