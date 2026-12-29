using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.User;

[Collection("IntegrationTests")]
public sealed class UserAccountExtensionsGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task GetMyAccountOverview_CompleteOnboardingTour_And_UpdateDevicePushToken_ShouldWork()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var (userId, token) = await RegisterAndLoginTestUserAsync(userClient, "acct_ext");

        var overviewBefore = await userClient.GetMyAccountOverviewAsync(
            new GetMyAccountOverviewGrpcRequest(),
            headers: AuthHeaders(token));

        Assert.Equal(userId.ToString("D"), overviewBefore.UserId);
        Assert.True(overviewBefore.HasPassword);
        Assert.False(overviewBefore.TwoFactorEnabled);
        Assert.False(overviewBefore.HasCompletedTour);
        Assert.Equal((int)UserAccountStatus.Active, overviewBefore.AccountStatus);

        // Complete onboarding tour
        var tourRes = await userClient.CompleteOnboardingTourAsync(
            new CompleteOnboardingTourGrpcRequest(),
            headers: AuthHeaders(token));
        Assert.True(tourRes.Success);

        var overviewAfter = await userClient.GetMyAccountOverviewAsync(
            new GetMyAccountOverviewGrpcRequest(),
            headers: AuthHeaders(token));
        Assert.True(overviewAfter.HasCompletedTour);

        // Register FCM push token for current session
        var setPushRes = await userClient.UpdateDevicePushTokenAsync(
            new UpdateDevicePushTokenGrpcRequest { FcmPushToken = "fcm_token_test_123456" },
            headers: AuthHeaders(token));
        Assert.True(setPushRes.Success);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var session = await db.Set<UserDeviceSession>().SingleAsync(s => s.UserId == userId);
            Assert.Equal("fcm_token_test_123456", session.FcmPushToken);
        }

        // Clear FCM push token
        var clearPushRes = await userClient.UpdateDevicePushTokenAsync(
            new UpdateDevicePushTokenGrpcRequest(),
            headers: AuthHeaders(token));
        Assert.True(clearPushRes.Success);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var session = await db.Set<UserDeviceSession>().SingleAsync(s => s.UserId == userId);
            Assert.Null(session.FcmPushToken);
        }
    }
}