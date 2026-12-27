using Ekip.Domain.Enums.Media;
using Ekip.Domain.Results;

namespace Ekip.Application.Interfaces;

public enum StorageBucketKind
{
    Private = 1,
    Public = 2
}

public sealed record PresignedUploadUrlResult(
    string UploadUrl,
    DateTime ExpiresAtUtc,
    IReadOnlyDictionary<string, string> RequiredHeaders);

public sealed record PresignedReadUrlResult(
    string ReadUrl,
    DateTime ExpiresAtUtc);

public sealed record StoredObjectMetadata(
    string ContentType,
    long ContentLengthBytes,
    string? ETag);

public interface IObjectStorageService
{
    Result ValidateUploadRequest(
        MediaUsageContext usageContext,
        string contentType,
        long fileSizeBytes);

    Task<PresignedUploadUrlResult> CreatePresignedUploadUrlAsync(
        StorageBucketKind bucket,
        string storageKey,
        string contentType,
        long contentLengthBytes,
        CancellationToken cancellationToken = default);

    Task<StoredObjectMetadata?> GetObjectMetadataAsync(
        StorageBucketKind bucket,
        string storageKey,
        CancellationToken cancellationToken = default);

    Task<PresignedReadUrlResult> CreatePresignedReadUrlAsync(
        StorageBucketKind bucket,
        string storageKey,
        TimeSpan? expiryOverride = null,
        CancellationToken cancellationToken = default);

    Task CopyObjectAsync(
        StorageBucketKind sourceBucket,
        string sourceKey,
        StorageBucketKind destinationBucket,
        string destinationKey,
        CancellationToken cancellationToken = default);

    Task<byte[]?> GetObjectBytesAsync(
        StorageBucketKind bucket,
        string storageKey,
        CancellationToken cancellationToken = default);

    string BuildPublicUrl(string storageKey);
}