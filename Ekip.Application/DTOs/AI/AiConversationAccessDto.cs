using Ekip.Domain.Enums.AI;

namespace Ekip.Application.DTOs.AI;

public sealed record AiConversationAccessDto(
    Guid Id,
    Guid UserId,
    AIContextMode ContextMode);