using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Messaging;

namespace Ekip.Application.Features.Messaging.Queries.GetEkipConversation;

public sealed record GetEkipConversationQuery(
    Guid EkipId,
    Guid ViewerUserId) : IQuery<ConversationListItemDto>;