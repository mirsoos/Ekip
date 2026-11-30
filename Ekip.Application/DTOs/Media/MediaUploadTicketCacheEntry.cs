using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.Media;

namespace Ekip.Application.DTOs.Media;
public sealed record MediaUploadTicketCacheEntry(
    Guid MediaAssetId,
    Guid UploaderId,
    MediaUsageContext UsageContext,
    StorageBucketKind Bucket,
    string StorageKey,
    string ContentType,
    long ExpectedFileSizeBytes,
    DateTime ExpiresAtUtc);