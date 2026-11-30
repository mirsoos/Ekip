namespace Ekip.Application.DTOs.Media;
public sealed record RequestMediaUploadResultDto(
    Guid MediaAssetId,
    string StorageKey,
    string UploadUrl,
    DateTime ExpiresAtUtc,
    IReadOnlyDictionary<string, string> RequiredHeaders);