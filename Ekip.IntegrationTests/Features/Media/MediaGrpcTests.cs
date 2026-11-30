using System.Net;
using System.Net.Http.Headers;
using Ekip.Api.Grpc.Admin;
using Ekip.Api.Grpc.Media;
using Ekip.Api.Grpc.Notification;
using Ekip.Api.Grpc.User;
using Ekip.Application.DTOs.Media;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.Media;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Errors.Media;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.Media;

[Collection("IntegrationTests")]
public sealed class MediaGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private static readonly HttpClient StorageHttpClient = new();

    [Fact]
    public async Task UserAvatar_PresignedUpload_Should_AutoApprove_PublishDirectly_And_RejectAdminModeration()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var mediaClient = new MediaGrpc.MediaGrpcClient(channel);

        var (userId, userToken) = await RegisterAndLoginTestUserAsync(userClient, "media_avatar");
        var (_, moderatorToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.Moderator);

        var imageBytes = CreateFakeJpegBytes("avatar-bytes");

        var uploadReq = await mediaClient.RequestMediaUploadAsync(new RequestMediaUploadGrpcRequest
        {
            UsageContext = (int)MediaUsageContext.UserAvatar,
            ContentType = "image/jpeg",
            FileSizeBytes = imageBytes.Length,
            FileName = "my-avatar.jpg"
        }, headers: AuthHeaders(userToken));

        var assetId = Guid.Parse(uploadReq.MediaAssetId);
        Assert.Equal($"users/{userId:D}/{assetId:D}", uploadReq.StorageKey);
        Assert.True(uploadReq.RequiredHeaders.ContainsKey("Content-Type"));

        await UploadBytesViaPresignedUrlAsync(uploadReq.UploadUrl, imageBytes, uploadReq.RequiredHeaders["Content-Type"]);

        var idempotencyKey = Guid.CreateVersion7().ToString("D");
        var completed = await mediaClient.CompleteMediaUploadAsync(new CompleteMediaUploadGrpcRequest
        {
            IdempotencyKey = idempotencyKey,
            MediaAssetId = uploadReq.MediaAssetId
        }, headers: AuthHeaders(userToken));

        Assert.Equal((int)MediaModerationStatus.Approved, completed.ModerationStatus);
        Assert.True(completed.HasPublicUrl);
        Assert.False(completed.HasNsfwProbability);

        // Idempotent retry returns the exact same asset
        var retryCompleted = await mediaClient.CompleteMediaUploadAsync(new CompleteMediaUploadGrpcRequest
        {
            IdempotencyKey = idempotencyKey,
            MediaAssetId = uploadReq.MediaAssetId
        }, headers: AuthHeaders(userToken));
        Assert.Equal(completed.Id, retryCompleted.Id);

        // Public CDN/MinIO URL is directly downloadable without auth
        var downloaded = await DownloadBytesAsync(completed.PublicUrl);
        Assert.Equal(imageBytes, downloaded);

        // Admin cannot moderate non-moderated contexts (UserAvatar)
        var modEx = await Assert.ThrowsAsync<RpcException>(() =>
            mediaClient.ModerateMediaByAdminAsync(new ModerateMediaByAdminGrpcRequest
            {
                MediaAssetId = completed.Id,
                Approve = false,
                Reason = "Should not be allowed",
                IpAddress = "10.100.0.1"
            }, headers: AuthHeaders(moderatorToken)).ResponseAsync);

        AssertRpcError(modEx, StatusCode.FailedPrecondition, MediaErrors.ModerationNotApplicable.Code);
    }

    [Fact]
    public async Task EkipCover_SafeUpload_Should_ScanApprove_CopyToPublicBucket_And_NotifyUploader()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var mediaClient = new MediaGrpc.MediaGrpcClient(channel);
        var notifClient = new NotificationGrpc.NotificationGrpcClient(channel);

        var (_, uploaderToken) = await RegisterAndLoginTestUserAsync(userClient, "media_cover_ok");
        var (_, viewerToken) = await RegisterAndLoginTestUserAsync(userClient, "media_cover_view");

        var imageBytes = CreateFakeJpegBytes("safe-ekip-cover");

        var uploadReq = await mediaClient.RequestMediaUploadAsync(new RequestMediaUploadGrpcRequest
        {
            UsageContext = (int)MediaUsageContext.EkipCover,
            ContentType = "image/jpeg",
            FileSizeBytes = imageBytes.Length,
            FileName = "mountain-hiking.jpg"
        }, headers: AuthHeaders(uploaderToken));

        await UploadBytesViaPresignedUrlAsync(uploadReq.UploadUrl, imageBytes, uploadReq.RequiredHeaders["Content-Type"]);

        var completed = await mediaClient.CompleteMediaUploadAsync(new CompleteMediaUploadGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            MediaAssetId = uploadReq.MediaAssetId
        }, headers: AuthHeaders(uploaderToken));

        Assert.Equal((int)MediaModerationStatus.Pending, completed.ModerationStatus);
        Assert.False(completed.HasPublicUrl);

        // Wait for async AI NSFW scan + copy to public bucket + notification
        MediaAssetGrpcDto? approvedDto = null;
        var approved = await WaitUntilAsync(async () =>
        {
            var dto = await mediaClient.GetMediaAssetAsync(
                new GetMediaAssetGrpcRequest { MediaAssetId = completed.Id },
                headers: AuthHeaders(uploaderToken));

            if (dto.ModerationStatus != (int)MediaModerationStatus.Approved || !dto.HasPublicUrl)
                return false;

            using var scope = Factory.Services.CreateScope();
            var storage = scope.ServiceProvider.GetRequiredService<IObjectStorageService>();
            var publicMeta = await storage.GetObjectMetadataAsync(StorageBucketKind.Public, dto.StorageKey);
            if (publicMeta is null)
                return false;

            approvedDto = dto;
            return true;
        }, TimeSpan.FromSeconds(15));

        Assert.True(approved, "Safe EkipCover was not scanned, approved, and copied to public bucket in time.");
        Assert.NotNull(approvedDto);
        Assert.True(approvedDto!.HasNsfwProbability);

        // Any viewer can now get the public URL and download the exact bytes
        var readUrlRes = await mediaClient.GetMediaReadUrlAsync(
            new GetMediaReadUrlGrpcRequest { MediaAssetId = completed.Id },
            headers: AuthHeaders(viewerToken));

        Assert.True(readUrlRes.IsPublicUrl);
        Assert.Equal(imageBytes, await DownloadBytesAsync(readUrlRes.ReadUrl));

        // Private archive copy is preserved (zero physical deletion)
        using (var scope = Factory.Services.CreateScope())
        {
            var storage = scope.ServiceProvider.GetRequiredService<IObjectStorageService>();
            var privateMeta = await storage.GetObjectMetadataAsync(StorageBucketKind.Private, approvedDto.StorageKey);
            Assert.NotNull(privateMeta);
        }

        // Uploader receives approval notification
        var notifDelivered = await WaitUntilAsync(async () =>
        {
            var list = await notifClient.GetUserNotificationsAsync(
                new GetUserNotificationsGrpcRequest { UnreadOnly = true },
                headers: AuthHeaders(uploaderToken));

            return list.Items.Any(n =>
                n.Type == (int)NotificationType.MediaModerationApproved &&
                n.ReferenceEntityId == completed.Id);
        }, TimeSpan.FromSeconds(10));

        Assert.True(notifDelivered, "MediaModerationApproved notification was not delivered.");
    }

    [Fact]
    public async Task EkipCover_NsfwRejected_Should_PreservePrivateFile_NeverPublish_ApplyPenalty_And_Notify()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var mediaClient = new MediaGrpc.MediaGrpcClient(channel);
        var notifClient = new NotificationGrpc.NotificationGrpcClient(channel);

        var (userId, userToken) = await RegisterAndLoginTestUserAsync(userClient, "media_cover_bad");

        // Ensure UserRegisteredConsumer has seeded UserGamificationSummary before triggering NSFW penalty
        var summaryReady = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            return await db.UserGamificationSummaries.AnyAsync(s => s.UserId == userId);
        }, TimeSpan.FromSeconds(10));
        Assert.True(summaryReady, "UserGamificationSummary was not seeded for test user.");

        var imageBytes = CreateFakeJpegBytes("rejected-cover");

        var uploadReq = await mediaClient.RequestMediaUploadAsync(new RequestMediaUploadGrpcRequest
        {
            UsageContext = (int)MediaUsageContext.EkipCover,
            ContentType = "image/jpeg",
            FileSizeBytes = imageBytes.Length,
            FileName = "nsfw-reject.jpg"
        }, headers: AuthHeaders(userToken));

        await UploadBytesViaPresignedUrlAsync(uploadReq.UploadUrl, imageBytes, uploadReq.RequiredHeaders["Content-Type"]);

        var completed = await mediaClient.CompleteMediaUploadAsync(new CompleteMediaUploadGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            MediaAssetId = uploadReq.MediaAssetId
        }, headers: AuthHeaders(userToken));

        var assetId = Guid.Parse(completed.Id);

        var penaltyApplied = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

            var asset = await db.MediaAssets.AsNoTracking().SingleAsync(m => m.Id == assetId);
            if (asset.ModerationStatus != MediaModerationStatus.Rejected)
                return false;

            return await db.ReputationLedgers.AsNoTracking().AnyAsync(l =>
                l.UserId == userId &&
                l.EventType == ReputationEventType.NsfwViolation &&
                l.ReferenceEntityId == assetId);
        }, TimeSpan.FromSeconds(15));

        Assert.True(penaltyApplied, "Rejected EkipCover did not record NsfwViolation penalty in time.");

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var storage = scope.ServiceProvider.GetRequiredService<IObjectStorageService>();

            var ledger = await db.ReputationLedgers.AsNoTracking().SingleAsync(l =>
                l.UserId == userId &&
                l.EventType == ReputationEventType.NsfwViolation &&
                l.ReferenceEntityId == assetId);

            Assert.Equal(-100, ledger.XpDelta);
            Assert.Equal(-50, ledger.HonorDelta);

            // ZERO physical deletion: still exists in Private bucket, NEVER copied to Public bucket
            var privateMeta = await storage.GetObjectMetadataAsync(StorageBucketKind.Private, completed.StorageKey);
            var publicMeta = await storage.GetObjectMetadataAsync(StorageBucketKind.Public, completed.StorageKey);
            Assert.NotNull(privateMeta);
            Assert.Null(publicMeta);
        }

        var notifDelivered = await WaitUntilAsync(async () =>
        {
            var list = await notifClient.GetUserNotificationsAsync(
                new GetUserNotificationsGrpcRequest { UnreadOnly = true },
                headers: AuthHeaders(userToken));

            return list.Items.Any(n =>
                n.Type == (int)NotificationType.MediaModerationRejected &&
                n.ReferenceEntityId == completed.Id);
        }, TimeSpan.FromSeconds(10));

        Assert.True(notifDelivered, "MediaModerationRejected notification was not delivered.");
    }

    [Fact]
    public async Task EkipCover_EscalatedToAdmin_Should_SupportPresignedAdminReview_Approve_AuditLog_And_Publish()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var mediaClient = new MediaGrpc.MediaGrpcClient(channel);

        var (_, userToken) = await RegisterAndLoginTestUserAsync(userClient, "media_escalate");
        var (adminId, moderatorToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.Moderator);

        var imageBytes = CreateFakeJpegBytes("borderline-cover");

        var uploadReq = await mediaClient.RequestMediaUploadAsync(new RequestMediaUploadGrpcRequest
        {
            UsageContext = (int)MediaUsageContext.EkipCover,
            ContentType = "image/jpeg",
            FileSizeBytes = imageBytes.Length,
            FileName = "nsfw-escalate.jpg"
        }, headers: AuthHeaders(userToken));

        await UploadBytesViaPresignedUrlAsync(uploadReq.UploadUrl, imageBytes, uploadReq.RequiredHeaders["Content-Type"]);

        var completed = await mediaClient.CompleteMediaUploadAsync(new CompleteMediaUploadGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            MediaAssetId = uploadReq.MediaAssetId
        }, headers: AuthHeaders(userToken));

        var assetId = Guid.Parse(completed.Id);

        var escalated = await WaitUntilAsync(async () =>
        {
            var dto = await mediaClient.GetMediaAssetByAdminAsync(
                new GetMediaAssetGrpcRequest { MediaAssetId = completed.Id },
                headers: AuthHeaders(moderatorToken));
            return dto.ModerationStatus == (int)MediaModerationStatus.EscalatedToAdmin;
        }, TimeSpan.FromSeconds(15));

        Assert.True(escalated, "Borderline EkipCover was not escalated to admin.");

        // Appears in moderation queue
        var queue = await mediaClient.GetPendingModerationMediaAsync(
            new GetPendingModerationMediaGrpcRequest
            {
                ModerationStatus = (int)MediaModerationStatus.EscalatedToAdmin,
                PageSize = 50
            },
            headers: AuthHeaders(moderatorToken));

        Assert.Contains(queue.Items, i => i.Id == completed.Id);

        // Admin gets short-lived Presigned GET URL from Private bucket and reads bytes
        var adminReadUrl = await mediaClient.GetMediaReadUrlByAdminAsync(
            new GetMediaReadUrlGrpcRequest { MediaAssetId = completed.Id },
            headers: AuthHeaders(moderatorToken));

        Assert.False(adminReadUrl.IsPublicUrl);
        Assert.NotNull(adminReadUrl.ExpiresAtUtc);
        Assert.Equal(imageBytes, await DownloadBytesAsync(adminReadUrl.ReadUrl));

        // Admin approves the cover
        var moderateRes = await mediaClient.ModerateMediaByAdminAsync(new ModerateMediaByAdminGrpcRequest
        {
            MediaAssetId = completed.Id,
            Approve = true,
            Reason = "Manually verified as safe.",
            IpAddress = "10.100.0.1"
        }, headers: AuthHeaders(moderatorToken));
        Assert.True(moderateRes.Success);

        // Verify AuditLog and server-side copy to Public bucket
        var published = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var storage = scope.ServiceProvider.GetRequiredService<IObjectStorageService>();
            return await storage.GetObjectMetadataAsync(StorageBucketKind.Public, completed.StorageKey) is not null;
        }, TimeSpan.FromSeconds(15));

        Assert.True(published, "Admin-approved EkipCover was not copied to Public bucket.");

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var auditExists = await db.AdminAuditLogs.AsNoTracking().AnyAsync(a =>
                a.AdminId == adminId &&
                a.ActionType == AdminActionType.ApproveMedia &&
                a.TargetEntity == nameof(MediaAsset) &&
                a.TargetId == assetId);

            Assert.True(auditExists, "AdminAuditLog entry for ApproveMedia was not recorded.");
        }
    }

    [Fact]
    public async Task MediaSecurityAndValidationGuards_Should_ProtectPrivateFilesAndRejectInvalidRequests()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var mediaClient = new MediaGrpc.MediaGrpcClient(channel);

        var (_, ownerToken) = await RegisterAndLoginTestUserAsync(userClient, "media_sec_owner");
        var (_, otherToken) = await RegisterAndLoginTestUserAsync(userClient, "media_sec_other");
        var (_, moderatorToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.Moderator);

        // 1. Disallowed MIME type rejected
        var badMimeEx = await Assert.ThrowsAsync<RpcException>(() =>
            mediaClient.RequestMediaUploadAsync(new RequestMediaUploadGrpcRequest
            {
                UsageContext = (int)MediaUsageContext.EkipCover,
                ContentType = "application/x-msdownload",
                FileSizeBytes = 1024
            }, headers: AuthHeaders(ownerToken)).ResponseAsync);
        AssertRpcError(badMimeEx, StatusCode.InvalidArgument, MediaErrors.InvalidContentType.Code);

        // 2. Oversized file rejected
        var oversizedEx = await Assert.ThrowsAsync<RpcException>(() =>
            mediaClient.RequestMediaUploadAsync(new RequestMediaUploadGrpcRequest
            {
                UsageContext = (int)MediaUsageContext.UserAvatar,
                ContentType = "image/jpeg",
                FileSizeBytes = 100_000_000
            }, headers: AuthHeaders(ownerToken)).ResponseAsync);
        AssertRpcError(oversizedEx, StatusCode.InvalidArgument, MediaErrors.InvalidFileSize.Code);

        // 3. Complete before uploading bytes to MinIO -> FILE_NOT_UPLOADED
        var chatBytes = CreateFakeJpegBytes("private-chat-attachment");
        var uploadReq = await mediaClient.RequestMediaUploadAsync(new RequestMediaUploadGrpcRequest
        {
            UsageContext = (int)MediaUsageContext.ChatAttachment,
            ContentType = "image/jpeg",
            FileSizeBytes = chatBytes.Length
        }, headers: AuthHeaders(ownerToken));

        var notUploadedEx = await Assert.ThrowsAsync<RpcException>(() =>
            mediaClient.CompleteMediaUploadAsync(new CompleteMediaUploadGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                MediaAssetId = uploadReq.MediaAssetId
            }, headers: AuthHeaders(ownerToken)).ResponseAsync);
        AssertRpcError(notUploadedEx, StatusCode.InvalidArgument, MediaErrors.FileNotUploaded.Code);

        // 4. Another user cannot hijack upload ticket
        var hijackEx = await Assert.ThrowsAsync<RpcException>(() =>
            mediaClient.CompleteMediaUploadAsync(new CompleteMediaUploadGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                MediaAssetId = uploadReq.MediaAssetId
            }, headers: AuthHeaders(otherToken)).ResponseAsync);
        AssertRpcError(hijackEx, StatusCode.PermissionDenied, MediaErrors.AccessDenied.Code);

        // 5. Upload ChatAttachment and verify ONLY owner can read it (neither other user nor admin)
        await UploadBytesViaPresignedUrlAsync(uploadReq.UploadUrl, chatBytes, uploadReq.RequiredHeaders["Content-Type"]);
        var chatMedia = await mediaClient.CompleteMediaUploadAsync(new CompleteMediaUploadGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            MediaAssetId = uploadReq.MediaAssetId
        }, headers: AuthHeaders(ownerToken));

        Assert.Equal((int)MediaModerationStatus.Approved, chatMedia.ModerationStatus);
        Assert.False(chatMedia.HasPublicUrl);

        var ownerRead = await mediaClient.GetMediaReadUrlAsync(
            new GetMediaReadUrlGrpcRequest { MediaAssetId = chatMedia.Id },
            headers: AuthHeaders(ownerToken));
        Assert.False(ownerRead.IsPublicUrl);
        Assert.Equal(chatBytes, await DownloadBytesAsync(ownerRead.ReadUrl));

        var otherReadEx = await Assert.ThrowsAsync<RpcException>(() =>
            mediaClient.GetMediaReadUrlAsync(
                new GetMediaReadUrlGrpcRequest { MediaAssetId = chatMedia.Id },
                headers: AuthHeaders(otherToken)).ResponseAsync);
        AssertRpcError(otherReadEx, StatusCode.PermissionDenied, MediaErrors.AccessDenied.Code);

        var adminChatReadEx = await Assert.ThrowsAsync<RpcException>(() =>
            mediaClient.GetMediaReadUrlByAdminAsync(
                new GetMediaReadUrlGrpcRequest { MediaAssetId = chatMedia.Id },
                headers: AuthHeaders(moderatorToken)).ResponseAsync);
        AssertRpcError(adminChatReadEx, StatusCode.PermissionDenied, MediaErrors.AccessDenied.Code);

        // 6. Regular user cannot call admin moderation endpoint
        var unauthAdminEx = await Assert.ThrowsAsync<RpcException>(() =>
            mediaClient.ModerateMediaByAdminAsync(new ModerateMediaByAdminGrpcRequest
            {
                MediaAssetId = chatMedia.Id,
                Approve = true
            }, headers: AuthHeaders(ownerToken)).ResponseAsync);
        Assert.Equal(StatusCode.Unauthenticated, unauthAdminEx.StatusCode);
    }

    private static byte[] CreateFakeJpegBytes(string seed)
    {
        var prefix = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 };
        var body = System.Text.Encoding.UTF8.GetBytes($"EKIP-MEDIA-TEST-{seed}-{Guid.NewGuid():N}");
        var suffix = new byte[] { 0xFF, 0xD9 };

        var result = new byte[prefix.Length + body.Length + suffix.Length];
        Buffer.BlockCopy(prefix, 0, result, 0, prefix.Length);
        Buffer.BlockCopy(body, 0, result, prefix.Length, body.Length);
        Buffer.BlockCopy(suffix, 0, result, prefix.Length + body.Length, suffix.Length);
        return result;
    }

    private static async Task UploadBytesViaPresignedUrlAsync(
        string uploadUrl,
        byte[] content,
        string contentType)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, uploadUrl)
        {
            Content = new ByteArrayContent(content)
        };
        request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);

        using var response = await StorageHttpClient.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<byte[]> DownloadBytesAsync(string url)
    {
        using var response = await StorageHttpClient.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsByteArrayAsync();
    }
}