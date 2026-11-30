using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Media;
using Ekip.Application.Mappings;
using Ekip.Domain.Entities.Media;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Media.Commands.CompleteMediaUpload;

internal sealed class CompleteMediaUploadCommandHandler(
    IMediaRepository mediaRepository,
    IObjectStorageService objectStorageService,
    ICacheService cacheService,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CompleteMediaUploadCommand, MediaAssetDto>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ResultCacheTtl = TimeSpan.FromMinutes(10);

    public async Task<Result<MediaAssetDto>> Handle(
        CompleteMediaUploadCommand request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.CompleteMediaUploadIdempotency(request.UploaderId, request.IdempotencyKey);
        var cachedAssetIdRaw = await idempotencyService.GetCachedResultAsync(cacheKey, cancellationToken);
        if (Guid.TryParseExact(cachedAssetIdRaw, "D", out var cachedAssetId))
        {
            var cachedAsset = await mediaRepository.GetByIdAsync(cachedAssetId, cancellationToken);
            if (cachedAsset is not null)
                return MediaDtoMapper.ToDto(cachedAsset, objectStorageService);
        }

        var lockKey = RedisSchemaKey.CompleteMediaUploadLock(request.MediaAssetId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return MediaErrors.UploadInProgress;

        try
        {
            var existingAsset = await mediaRepository.GetByIdAsync(request.MediaAssetId, cancellationToken);
            if (existingAsset is not null)
            {
                if (existingAsset.UploaderId != request.UploaderId)
                    return MediaErrors.AccessDenied;

                return MediaDtoMapper.ToDto(existingAsset, objectStorageService);
            }

            var ticketKey = RedisSchemaKey.MediaUploadTicket(request.MediaAssetId);
            var ticket = await cacheService.GetAsync<MediaUploadTicketCacheEntry>(ticketKey, cancellationToken);
            if (ticket is null)
                return MediaErrors.UploadTicketNotFoundOrExpired;

            if (ticket.UploaderId != request.UploaderId)
                return MediaErrors.AccessDenied;

            var metadata = await objectStorageService.GetObjectMetadataAsync(
                ticket.Bucket,
                ticket.StorageKey,
                cancellationToken);

            if (metadata is null)
                return MediaErrors.FileNotUploaded;

            var actualContentType = NormalizeMimeType(metadata.ContentType);
            if (!string.Equals(actualContentType, ticket.ContentType, StringComparison.OrdinalIgnoreCase))
                return MediaErrors.UploadedFileMismatch;

            var actualValidation = objectStorageService.ValidateUploadRequest(
                ticket.UsageContext,
                actualContentType,
                metadata.ContentLengthBytes);

            if (actualValidation.IsFailure)
                return actualValidation.Error;

            if (await mediaRepository.ExistsByStorageKeyAsync(ticket.StorageKey, cancellationToken))
                return MediaErrors.StorageKeyAlreadyRegistered;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            var assetResult = MediaAsset.Create(
                uploaderId: request.UploaderId,
                usageContext: ticket.UsageContext,
                storageKey: ticket.StorageKey,
                utcNow: utcNow,
                assetId: ticket.MediaAssetId);

            if (assetResult.IsFailure)
                return assetResult.Error;

            mediaRepository.Add(assetResult.Value);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            await cacheService.RemoveAsync(ticketKey, cancellationToken);
            await idempotencyService.SetCachedResultAsync(
                cacheKey,
                assetResult.Value.Id.ToString("D"),
                ResultCacheTtl,
                cancellationToken);

            return MediaDtoMapper.ToDto(assetResult.Value, objectStorageService);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }

    private static string NormalizeMimeType(string contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
            return string.Empty;

        var semicolonIndex = contentType.IndexOf(';');
        var raw = semicolonIndex >= 0 ? contentType[..semicolonIndex] : contentType;
        return raw.Trim().ToLowerInvariant();
    }
}