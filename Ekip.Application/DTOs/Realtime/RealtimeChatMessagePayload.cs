namespace Ekip.Application.DTOs.Realtime;
public sealed record RealtimeChatMessagePayload(
    Guid ConversationId,
    Guid MessageId,
    Guid SenderId,
    string PreviewText,
    DateTime CreatedAtUtc);