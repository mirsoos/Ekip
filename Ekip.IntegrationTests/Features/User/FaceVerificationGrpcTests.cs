using Ekip.Api.Grpc.Gamification;
using Ekip.Api.Grpc.Media;
using Ekip.Api.Grpc.User;
using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Enums.User;
using Ekip.Infrastructure.FaceRecognization;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using Xunit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.IntegrationTests.Features.User;

[Collection("IntegrationTests")]
public sealed class FaceVerificationGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private static readonly byte[] MinimalPngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [Fact]
    public async Task FaceVerification_FullFlow_AvatarReVerify_ClearAvatarRevoke_And_Guards_ShouldWork()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var mediaClient = new MediaGrpc.MediaGrpcClient(channel);

        var (userId, token) = await RegisterAndLoginTestUserAsync(userClient, "face_flow");
        var (_, otherToken) = await RegisterAndLoginTestUserAsync(userClient, "face_other");

        // 1. Cannot submit verification without an avatar
        var selfieAssetId = await UploadApprovedMediaAsync(
            mediaClient, token, MediaUsageContext.FaceVerificationSelfie, "selfie.png");

        var noAvatarEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.SubmitFaceVerificationAsync(
                new SubmitFaceVerificationGrpcRequest { SelfieMediaAssetId = selfieAssetId.ToString("D") },
                headers: AuthHeaders(token));
        });
        AssertRpcError(noAvatarEx, StatusCode.FailedPrecondition, "USER.AVATAR_REQUIRED_FOR_FACE_VERIFICATION");

        // 2. Selfie asset must be stored in private bucket (never public)
        var readUrlRes = await mediaClient.GetMediaReadUrlAsync(
            new GetMediaReadUrlGrpcRequest { MediaAssetId = selfieAssetId.ToString("D") },
            headers: AuthHeaders(token));
        Assert.False(readUrlRes.IsPublicUrl);

        // 3. Cannot submit another user's selfie or an avatar asset as selfie
        var otherSelfieId = await UploadApprovedMediaAsync(
            mediaClient, otherToken, MediaUsageContext.FaceVerificationSelfie, "other_selfie.png");

        var avatarAssetId = await UploadApprovedMediaAsync(
            mediaClient, token, MediaUsageContext.UserAvatar, "avatar1.png");
        await userClient.UpdateProfileMediaAsync(
            new UpdateProfileMediaGrpcRequest { AvatarAssetId = avatarAssetId.ToString("D") },
            headers: AuthHeaders(token));

        var foreignSelfieEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.SubmitFaceVerificationAsync(
                new SubmitFaceVerificationGrpcRequest { SelfieMediaAssetId = otherSelfieId.ToString("D") },
                headers: AuthHeaders(token));
        });
        AssertRpcError(foreignSelfieEx, StatusCode.InvalidArgument, "USER.INVALID_SELFIE_MEDIA_ASSET");

        var wrongContextEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.SubmitFaceVerificationAsync(
                new SubmitFaceVerificationGrpcRequest { SelfieMediaAssetId = avatarAssetId.ToString("D") },
                headers: AuthHeaders(token));
        });
        AssertRpcError(wrongContextEx, StatusCode.InvalidArgument, "USER.INVALID_SELFIE_MEDIA_ASSET");

        // 4. Valid submission -> Pending -> Async Consumer approves & persists VerifiedFaceAssetId
        var submitRes = await userClient.SubmitFaceVerificationAsync(
            new SubmitFaceVerificationGrpcRequest { SelfieMediaAssetId = selfieAssetId.ToString("D") },
            headers: AuthHeaders(token));
        Assert.Equal((int)FaceVerificationStatus.Pending, submitRes.Status);

        var verified = await WaitUntilAsync(async () =>
        {
            var status = await userClient.GetMyFaceVerificationStatusAsync(
                new GetMyFaceVerificationStatusGrpcRequest(),
                headers: AuthHeaders(token));
            return status.IsFaceVerified && status.LatestAttempt?.Status == (int)FaceVerificationStatus.Approved;
        }, TimeSpan.FromSeconds(15));
        Assert.True(verified, "Timed out waiting for FaceVerificationRequestedConsumer.");

        var statusAfter = await userClient.GetMyFaceVerificationStatusAsync(
            new GetMyFaceVerificationStatusGrpcRequest(),
            headers: AuthHeaders(token));
        Assert.True(statusAfter.IsFaceVerified);
        Assert.Equal(selfieAssetId.ToString("D"), statusAfter.VerifiedFaceAssetId);
        Assert.NotNull(statusAfter.LatestAttempt);
        Assert.True(statusAfter.LatestAttempt.SimilarityScore > 0.8);

        var profileAfter = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userId.ToString("D") },
            headers: AuthHeaders(token));
        Assert.True(profileAfter.IsFaceVerified);

        var gamificationClient = new GamificationGrpc.GamificationGrpcClient(channel);
        var badgeUnlocked = await WaitUntilAsync(async () =>
        {
            var badges = await gamificationClient.GetUserBadgesAsync(
                new GetUserBadgesGrpcRequest(),
                headers: AuthHeaders(token));
            return badges.Items.Any(b => b.Code == "verified_member" && b.IsUnlocked);
        }, TimeSpan.FromSeconds(15));
        Assert.True(badgeUnlocked, "Timed out waiting for verified_member badge unlock.");

        // 5. Immediate repeat hits Redis cooldown, and once cooldown clears, IsFaceVerified blocks it
        var cooldownEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.SubmitFaceVerificationAsync(
                new SubmitFaceVerificationGrpcRequest { SelfieMediaAssetId = selfieAssetId.ToString("D") },
                headers: AuthHeaders(token));
        });
        AssertRpcError(cooldownEx, StatusCode.ResourceExhausted, "USER.FACE_VERIFICATION_COOLDOWN");

        using (var scope = Factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            await cache.RemoveAsync(RedisSchemaKey.FaceVerificationCooldown(userId));
        }

        var alreadyEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.SubmitFaceVerificationAsync(
                new SubmitFaceVerificationGrpcRequest { SelfieMediaAssetId = selfieAssetId.ToString("D") },
                headers: AuthHeaders(token));
        });
        AssertRpcError(alreadyEx, StatusCode.FailedPrecondition, "USER.FACE_ALREADY_VERIFIED");

        // 6. Updating avatar triggers automatic re-verification against the stored selfie
        var newAvatarId = await UploadApprovedMediaAsync(
            mediaClient, token, MediaUsageContext.UserAvatar, "avatar2.png");
        await userClient.UpdateProfileMediaAsync(
            new UpdateProfileMediaGrpcRequest { AvatarAssetId = newAvatarId.ToString("D") },
            headers: AuthHeaders(token));

        var reVerified = await WaitUntilAsync(async () =>
        {
            var status = await userClient.GetMyFaceVerificationStatusAsync(
                new GetMyFaceVerificationStatusGrpcRequest(),
                headers: AuthHeaders(token));
            return status.LatestAttempt?.IsAvatarReVerification == true &&
                   status.LatestAttempt.AvatarAssetId == newAvatarId.ToString("D") &&
                   status.LatestAttempt.Status == (int)FaceVerificationStatus.Approved;
        }, TimeSpan.FromSeconds(15));
        Assert.True(reVerified, "Timed out waiting for automatic avatar re-verification.");

        // 7. Clearing avatar revokes face verification badge and allows future re-verification
        await userClient.UpdateProfileMediaAsync(
            new UpdateProfileMediaGrpcRequest { ClearAvatar = true },
            headers: AuthHeaders(token));

        var statusRevoked = await userClient.GetMyFaceVerificationStatusAsync(
            new GetMyFaceVerificationStatusGrpcRequest(),
            headers: AuthHeaders(token));
        Assert.False(statusRevoked.IsFaceVerified);
        Assert.False(statusRevoked.HasVerifiedFaceAssetId);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var hasRevokeNotification = await db.Set<NotificationEntity>()
                .AnyAsync(n => n.RecipientId == userId && n.Type == NotificationType.FaceVerificationRevoked);
            Assert.True(hasRevokeNotification);
        }
    }

    [Fact]
    public async Task DeterministicFaceVerificationService_ShouldHandleMatch_Mismatch_Spoof_And_Failure()
    {
        var service = new DeterministicFaceVerificationService(
            Options.Create(new FaceVerificationOptions { CooldownSeconds = 60 }));

        var match = await service.VerifyFacesAsync(
            StorageBucketKind.Public, "users/1/avatar.png",
            StorageBucketKind.Private, "users/1/selfie.png",
            checkLiveness: true);
        Assert.True(match.IsSuccess);
        Assert.True(match.IsMatch);

        var mismatch = await service.VerifyFacesAsync(
            StorageBucketKind.Public, "users/1/face-mismatch.png",
            StorageBucketKind.Private, "users/1/selfie.png",
            checkLiveness: true);
        Assert.True(mismatch.IsSuccess);
        Assert.False(mismatch.IsMatch);

        var spoof = await service.VerifyFacesAsync(
            StorageBucketKind.Public, "users/1/avatar.png",
            StorageBucketKind.Private, "users/1/face-spoof.png",
            checkLiveness: true);
        Assert.True(spoof.IsSuccess);
        Assert.False(spoof.IsMatch);
        Assert.Contains("Liveness", spoof.FailureReason);

        var fail = await service.VerifyFacesAsync(
            StorageBucketKind.Public, "users/1/avatar.png",
            StorageBucketKind.Private, "users/1/face-fail.png",
            checkLiveness: true);
        Assert.False(fail.IsSuccess);
    }

    private static async Task<Guid> UploadApprovedMediaAsync(
        MediaGrpc.MediaGrpcClient mediaClient,
        string token,
        MediaUsageContext usageContext,
        string fileName)
    {
        var uploadTicket = await mediaClient.RequestMediaUploadAsync(new RequestMediaUploadGrpcRequest
        {
            UsageContext = (int)usageContext,
            ContentType = "image/png",
            FileSizeBytes = MinimalPngBytes.Length,
            FileName = fileName
        }, headers: AuthHeaders(token));

        using var http = new HttpClient();
        using var content = new ByteArrayContent(MinimalPngBytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");

        using var putResponse = await http.PutAsync(uploadTicket.UploadUrl, content);
        putResponse.EnsureSuccessStatusCode();

        var completed = await mediaClient.CompleteMediaUploadAsync(new CompleteMediaUploadGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            MediaAssetId = uploadTicket.MediaAssetId
        }, headers: AuthHeaders(token));

        return Guid.Parse(completed.Id);
    }
}