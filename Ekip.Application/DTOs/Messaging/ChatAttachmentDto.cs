namespace Ekip.Application.DTOs.Messaging;
public sealed record ChatAttachmentDto(
    Guid AssetId,
    string FileName,
    string MimeType,
    long FileSizeBytes,
    int? DurationSeconds,
    int? Width,
    int? Height);