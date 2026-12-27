using System.Buffers;
using System.Text;
using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.Media;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Media.Commands.RequestMediaUpload;

internal sealed class RequestMediaUploadCommandHandler(
    IObjectStorageService objectStorageService,
    ICacheService cacheService,
    TimeProvider timeProvider) : ICommandHandler<RequestMediaUploadCommand, RequestMediaUploadResultDto>
{
    private static readonly TimeSpan TicketExpiryGrace = TimeSpan.FromMinutes(2);
    private static readonly SearchValues<char> SafeSlugChars =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyz0123456789-_");

    public async Task<Result<RequestMediaUploadResultDto>> Handle(
        RequestMediaUploadCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedContentType = request.ContentType.Trim().ToLowerInvariant();

        var validationResult = objectStorageService.ValidateUploadRequest(
            request.UsageContext,
            normalizedContentType,
            request.FileSizeBytes);

        if (validationResult.IsFailure)
            return validationResult.Error;

        var assetId = Guid.CreateVersion7();
        var targetBucket = MediaAsset.IsPublicContext(request.UsageContext) &&
                           !MediaAsset.RequiresModeration(request.UsageContext)
            ? StorageBucketKind.Public
            : StorageBucketKind.Private;

        var storageKey = BuildStorageKey(
            request.UsageContext,
            request.UploaderId,
            assetId,
            request.FileName);

        var presigned = await objectStorageService.CreatePresignedUploadUrlAsync(
            targetBucket,
            storageKey,
            normalizedContentType,
            request.FileSizeBytes,
            cancellationToken);

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var ticketTtl = (presigned.ExpiresAtUtc - utcNow) + TicketExpiryGrace;
        if (ticketTtl < TicketExpiryGrace)
            ticketTtl = TicketExpiryGrace;

        var ticket = new MediaUploadTicketCacheEntry(
            MediaAssetId: assetId,
            UploaderId: request.UploaderId,
            UsageContext: request.UsageContext,
            Bucket: targetBucket,
            StorageKey: storageKey,
            ContentType: normalizedContentType,
            ExpectedFileSizeBytes: request.FileSizeBytes,
            ExpiresAtUtc: presigned.ExpiresAtUtc);

        await cacheService.SetAsync(
            RedisSchemaKey.MediaUploadTicket(assetId),
            ticket,
            ticketTtl,
            cancellationToken);

        return new RequestMediaUploadResultDto(
            assetId,
            storageKey,
            presigned.UploadUrl,
            presigned.ExpiresAtUtc,
            presigned.RequiredHeaders);
    }

    private static string BuildStorageKey(
        MediaUsageContext usageContext,
        Guid uploaderId,
        Guid assetId,
        string? fileName)
    {
        return usageContext switch
        {
            MediaUsageContext.UserAvatar => $"users/{uploaderId:D}/{assetId:D}",
            MediaUsageContext.UserBanner => $"users/{uploaderId:D}/{assetId:D}",
            MediaUsageContext.EkipCover => AppendOptionalSlug($"ekips/covers/{uploaderId:D}/{assetId:D}", fileName),
            MediaUsageContext.ChatAttachment => $"chat/attachments/{uploaderId:D}/{assetId:D}",
            MediaUsageContext.ChatTheme => $"chat/themes/{uploaderId:D}/{assetId:D}",
            MediaUsageContext.AbuseReportEvidence => $"moderation/evidence/{uploaderId:D}/{assetId:D}",
            MediaUsageContext.FaceVerificationSelfie => $"users/face-verifications/{uploaderId:D}/{assetId:D}",
            _ => throw new ArgumentOutOfRangeException(nameof(usageContext), usageContext, "Unsupported media usage context.")
        };
    }

    private static string AppendOptionalSlug(string baseKey, string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return baseKey;

        var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName.Trim()).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(nameWithoutExt))
            return baseKey;

        var builder = new StringBuilder(Math.Min(nameWithoutExt.Length, 40));
        foreach (var ch in nameWithoutExt)
        {
            if (builder.Length >= 40)
                break;

            if (SafeSlugChars.Contains(ch))
                builder.Append(ch);
        }

        return builder.Length == 0 ? baseKey : $"{baseKey}-{builder}";
    }
}