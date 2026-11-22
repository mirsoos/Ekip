namespace Ekip.Application.DTOs.AI;

public readonly record struct AiConversationListCursor(
    DateTime LastActivityAtUtc,
    Guid Id);