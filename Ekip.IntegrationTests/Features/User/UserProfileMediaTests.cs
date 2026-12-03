using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.Media;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Errors.Media;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.User;

[Collection("IntegrationTests")]
public sealed class UserProfileMediaTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task UpdateProfileMedia_Should_UpdateClearAndEnforceSecurityAndValidationRules()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var (userId, userToken) = await RegisterAndLoginTestUserAsync(userClient, "prof_media");
        var (otherUserId, _) = await RegisterAndLoginTestUserAsync(userClient, "prof_media_other");

        var avatarId = await SeedMediaAssetAsync(userId, MediaUsageContext.UserAvatar);
        var bannerId = await SeedMediaAssetAsync(userId, MediaUsageContext.UserBanner);
        var coverId = await SeedMediaAssetAsync(userId, MediaUsageContext.EkipCover);
        var otherAvatarId = await SeedMediaAssetAsync(otherUserId, MediaUsageContext.UserAvatar);

        // 1. Attach both avatar and banner
        var attachRes = await userClient.UpdateProfileMediaAsync(new UpdateProfileMediaGrpcRequest
        {
            AvatarAssetId = avatarId.ToString("D"),
            BannerAssetId = bannerId.ToString("D")
        }, headers: AuthHeaders(userToken));
        Assert.True(attachRes.Success);

        var profile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userId.ToString("D") },
            headers: AuthHeaders(userToken));
        Assert.Equal(avatarId.ToString("D"), profile.AvatarAssetId);
        Assert.Equal(bannerId.ToString("D"), profile.BannerAssetId);

        // 2. Clear only avatar -> banner remains intact
        var clearRes = await userClient.UpdateProfileMediaAsync(new UpdateProfileMediaGrpcRequest
        {
            ClearAvatar = true
        }, headers: AuthHeaders(userToken));
        Assert.True(clearRes.Success);

        var profileAfterClear = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userId.ToString("D") },
            headers: AuthHeaders(userToken));
        Assert.False(profileAfterClear.HasAvatarAssetId);
        Assert.Equal(bannerId.ToString("D"), profileAfterClear.BannerAssetId);

        // 3. Cannot attach another user's avatar
        var stolenEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.UpdateProfileMediaAsync(new UpdateProfileMediaGrpcRequest
            {
                AvatarAssetId = otherAvatarId.ToString("D")
            }, headers: AuthHeaders(userToken)).ResponseAsync);
        AssertRpcError(stolenEx, StatusCode.PermissionDenied, MediaErrors.AccessDenied.Code);

        // 4. Cannot attach wrong usage context (EkipCover as UserAvatar)
        var wrongCtxEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.UpdateProfileMediaAsync(new UpdateProfileMediaGrpcRequest
            {
                AvatarAssetId = coverId.ToString("D")
            }, headers: AuthHeaders(userToken)).ResponseAsync);
        AssertRpcError(wrongCtxEx, StatusCode.InvalidArgument, MediaErrors.InvalidUsageContext.Code);

        // 5. Conflicting ClearAvatar + AvatarAssetId rejected
        var conflictEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.UpdateProfileMediaAsync(new UpdateProfileMediaGrpcRequest
            {
                AvatarAssetId = avatarId.ToString("D"),
                ClearAvatar = true
            }, headers: AuthHeaders(userToken)).ResponseAsync);
        AssertRpcError(conflictEx, StatusCode.InvalidArgument, MediaErrors.InvalidMediaAssetId.Code);

        // 6. Empty no-op request rejected
        var emptyEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.UpdateProfileMediaAsync(
                new UpdateProfileMediaGrpcRequest(),
                headers: AuthHeaders(userToken)).ResponseAsync);
        AssertRpcError(emptyEx, StatusCode.InvalidArgument, MediaErrors.InvalidMediaAssetId.Code);
    }

    private async Task<Guid> SeedMediaAssetAsync(Guid uploaderId, MediaUsageContext usageContext)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var assetId = Guid.CreateVersion7();
        var asset = MediaAsset.Create(
            uploaderId,
            usageContext,
            $"test/{uploaderId:D}/{assetId:D}",
            DateTime.UtcNow,
            assetId: assetId).Value;

        db.MediaAssets.Add(asset);
        await db.SaveChangesAsync();
        return asset.Id;
    }
}