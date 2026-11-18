using System.Text.Json.Serialization;

namespace Ekip.Application.DTOs.Messaging;

public readonly record struct ConversationListCursor(
    [property: JsonRequired] DateTime LastActivityUtc,
    [property: JsonRequired] Guid Id);