using System.Text.Json.Serialization;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Results;

namespace Ekip.Domain.ValueObjects.Messaging;

public sealed record ChatAttachment
{
    public const long MaxFileSizeBytes = 100L * 1024 * 1024; // 100 MB

    public Guid AssetId { get; }
    public string FileName { get; }
    public string MimeType { get; }
    public long FileSizeBytes { get; }
    public int? DurationSeconds { get; }
    public int? Width { get; }
    public int? Height { get; }

    [JsonConstructor]
    internal ChatAttachment(
        Guid assetId,
        string fileName,
        string mimeType,
        long fileSizeBytes,
        int? durationSeconds = null,
        int? width = null,
        int? height = null)
    {
        AssetId = assetId;
        FileName = fileName;
        MimeType = mimeType;
        FileSizeBytes = fileSizeBytes;
        DurationSeconds = durationSeconds;
        Width = width;
        Height = height;
    }

    public static Result<ChatAttachment> Create(
        Guid assetId,
        string fileName,
        string mimeType,
        long fileSizeBytes,
        int? durationSeconds = null,
        int? width = null,
        int? height = null)
    {
        List<Error>? errors = null;

        if (assetId == Guid.Empty)
        {
            errors ??= [];
            errors.Add(MessagingErrors.InvalidAttachmentAssetId);
        }

        var normalizedFileName = fileName?.Trim() ?? string.Empty;
        if (normalizedFileName.Length is < 1 or > 255)
        {
            errors ??= [];
            errors.Add(MessagingErrors.InvalidAttachmentFileName);
        }

        var normalizedMimeType = mimeType?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalizedMimeType.Length is < 3 or > 100 || !normalizedMimeType.Contains('/'))
        {
            errors ??= [];
            errors.Add(MessagingErrors.InvalidAttachmentMimeType);
        }

        if (fileSizeBytes is < 1 or > MaxFileSizeBytes)
        {
            errors ??= [];
            errors.Add(MessagingErrors.InvalidAttachmentFileSize);
        }

        if ((durationSeconds.HasValue && durationSeconds.Value <= 0) ||
            (width.HasValue && width.Value <= 0) ||
            (height.HasValue && height.Value <= 0))
        {
            errors ??= [];
            errors.Add(MessagingErrors.InvalidAttachmentDimensions);
        }

        if (errors is not null)
        {
            return errors.Count == 1 ? errors[0] : new ValidationError(errors);
        }

        return new ChatAttachment(
            assetId,
            normalizedFileName,
            normalizedMimeType,
            fileSizeBytes,
            durationSeconds,
            width,
            height);
    }
}