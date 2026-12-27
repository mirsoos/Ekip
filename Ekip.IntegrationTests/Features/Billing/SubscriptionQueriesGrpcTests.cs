using Ekip.Api.Grpc.Billing;
using Ekip.Api.Grpc.User;
using Ekip.IntegrationTests.Infrastructure;
using Grpc.Core;
using Xunit;

namespace Ekip.IntegrationTests.Features.Billing;

[Collection("IntegrationTests")]
public sealed class SubscriptionQueriesGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task GetSubscriptionPlans_And_GetMySubscription_ShouldReturnCatalog_And_UserSubscription()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var billingClient = new BillingGrpc.BillingGrpcClient(channel);

        await EnsureFreeTierSubscriptionPlanExistsAsync();
        var (_, token) = await RegisterAndLoginTestUserAsync(userClient, "sub_read");

        var unauthEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await billingClient.GetSubscriptionPlansAsync(new GetSubscriptionPlansGrpcRequest());
        });
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);

        var plansRes = await billingClient.GetSubscriptionPlansAsync(
            new GetSubscriptionPlansGrpcRequest(),
            headers: AuthHeaders(token));

        Assert.NotEmpty(plansRes.Items);
        Assert.Contains(plansRes.Items, p => p.Code == "FREE_TIER");

        // Verify ascending sort by price_amount
        for (var i = 1; i < plansRes.Items.Count; i++)
            Assert.True(plansRes.Items[i].PriceAmount >= plansRes.Items[i - 1].PriceAmount);

        var mySub = await billingClient.GetMySubscriptionAsync(
            new GetMySubscriptionGrpcRequest(),
            headers: AuthHeaders(token));

        Assert.True(mySub.HasSubscription);
        Assert.True(mySub.IsActive);
        Assert.Equal("FREE_TIER", mySub.PlanCode);
        Assert.NotNull(mySub.Entitlements);
        Assert.True(mySub.AiQuotaLimit > 0);
    }
}