namespace Ekip.Application.DTOs.Support;

public sealed record TicketMessageDto(
    Guid Id,
    Guid TicketId,
    Guid SenderId,
    bool IsFromAdmin,
    string MessageText,
    IReadOnlyCollection<Guid> AttachmentAssetIds,
    DateTime CreatedAtUtc);