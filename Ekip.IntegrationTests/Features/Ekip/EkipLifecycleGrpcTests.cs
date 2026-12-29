using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.EkipApplication;
using Ekip.Api.Grpc.Messaging;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Enums.Ekip;
using Ekip.IntegrationTests.Infrastructure;
using Grpc.Core;
using Xunit;

namespace Ekip.IntegrationTests.Features.Ekip;

[Collection("IntegrationTests")]
public sealed class EkipLifecycleGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task CancelEkip_LeaveEkip_And_KickEkipMember_ShouldEnforceGuards_And_SyncCountsAndChat()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var appClient = new EkipApplicationGrpc.EkipApplicationGrpcClient(channel);
        var messagingClient = new MessagingGrpc.MessagingGrpcClient(channel);

        var (hostId, hostToken) = await RegisterAndLoginTestUserAsync(userClient, "lc_host");
        var (member1Id, member1Token) = await RegisterAndLoginTestUserAsync(userClient, "lc_m1");
        var (member2Id, member2Token) = await RegisterAndLoginTestUserAsync(userClient, "lc_m2");
        var cityId = await GetOrCreateTestCityIdAsync();

        var ekipId = await CreateEkipAsync(ekipClient, hostToken, cityId, maxMembers: 3);

        var app1 = await appClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Member one joining ekip."
        }, headers: AuthHeaders(member1Token));

        var app2 = await appClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Member two joining ekip."
        }, headers: AuthHeaders(member2Token));

        await appClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            ApplicationId = app1.ApplicationId
        }, headers: AuthHeaders(hostToken));

        await appClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            ApplicationId = app2.ApplicationId
        }, headers: AuthHeaders(hostToken));

        // 1. Ekip should now be Full (3/3)
        var fullDetails = await ekipClient.GetEkipDetailsAsync(
            new GetEkipDetailsGrpcRequest { EkipId = ekipId.ToString("D") },
            headers: AuthHeaders(hostToken));
        Assert.Equal((int)EkipLifecycleStatus.Full, fullDetails.LifecycleStatus);
        Assert.Equal(3, fullDetails.ApprovedMembersCount);

        // 2. Host cannot leave own ekip or kick self
        var hostLeaveEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.LeaveEkipAsync(
                new LeaveEkipGrpcRequest { EkipId = ekipId.ToString("D") },
                headers: AuthHeaders(hostToken));
        });
        AssertRpcError(hostLeaveEx, StatusCode.FailedPrecondition, "EKIP.HOST_CANNOT_LEAVE");

        var kickSelfEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.KickEkipMemberAsync(new KickEkipMemberGrpcRequest
            {
                EkipId = ekipId.ToString("D"),
                TargetUserId = hostId.ToString("D"),
                Reason = "Cannot kick host"
            }, headers: AuthHeaders(hostToken));
        });
        AssertRpcError(kickSelfEx, StatusCode.FailedPrecondition, "EKIP.HOST_CANNOT_BE_KICKED");

        // 3. Member1 leaves -> Full flips back to Published (2/3) and chat access is removed
        var leaveRes = await ekipClient.LeaveEkipAsync(
            new LeaveEkipGrpcRequest { EkipId = ekipId.ToString("D") },
            headers: AuthHeaders(member1Token));
        Assert.True(leaveRes.Success);

        var afterLeave = await ekipClient.GetEkipDetailsAsync(
            new GetEkipDetailsGrpcRequest { EkipId = ekipId.ToString("D") },
            headers: AuthHeaders(hostToken));
        Assert.Equal((int)EkipLifecycleStatus.Published, afterLeave.LifecycleStatus);
        Assert.Equal(2, afterLeave.ApprovedMembersCount);

        // 4. Non-host cannot kick or cancel
        var nonHostKickEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.KickEkipMemberAsync(new KickEkipMemberGrpcRequest
            {
                EkipId = ekipId.ToString("D"),
                TargetUserId = member2Id.ToString("D"),
                Reason = "Unauthorized attempt"
            }, headers: AuthHeaders(member1Token));
        });
        AssertRpcError(nonHostKickEx, StatusCode.PermissionDenied, "EKIP.UNAUTHORIZED_HOST_ACTION");

        var nonHostCancelEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CancelEkipAsync(new CancelEkipGrpcRequest
            {
                EkipId = ekipId.ToString("D"),
                Reason = "Unauthorized cancel"
            }, headers: AuthHeaders(member2Token));
        });
        AssertRpcError(nonHostCancelEx, StatusCode.PermissionDenied, "EKIP.UNAUTHORIZED_HOST_ACTION");

        // 5. Host kicks Member2 -> count drops to 1
        var kickRes = await ekipClient.KickEkipMemberAsync(new KickEkipMemberGrpcRequest
        {
            EkipId = ekipId.ToString("D"),
            TargetUserId = member2Id.ToString("D"),
            Reason = "Repeated guideline issue"
        }, headers: AuthHeaders(hostToken));
        Assert.True(kickRes.Success);

        var afterKick = await ekipClient.GetEkipDetailsAsync(
            new GetEkipDetailsGrpcRequest { EkipId = ekipId.ToString("D") },
            headers: AuthHeaders(hostToken));
        Assert.Equal(1, afterKick.ApprovedMembersCount);

        // Verify kicked member cannot access group conversation once synced
        var kickedFromChat = await WaitUntilAsync(async () =>
        {
            try
            {
                await messagingClient.GetEkipConversationAsync(
                    new GetEkipConversationGrpcRequest { EkipId = ekipId.ToString("D") },
                    headers: AuthHeaders(member2Token));
                return false;
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
            {
                return true;
            }
            catch (RpcException)
            {
                return false;
            }
        }, TimeSpan.FromSeconds(15));
        Assert.True(kickedFromChat, "Timed out waiting for kicked member removal from group conversation.");

        // 6. Host cancels ekip
        var cancelRes = await ekipClient.CancelEkipAsync(new CancelEkipGrpcRequest
        {
            EkipId = ekipId.ToString("D"),
            Reason = "Venue closed unexpectedly"
        }, headers: AuthHeaders(hostToken));
        Assert.True(cancelRes.Success);

        var canceledDetails = await ekipClient.GetEkipDetailsAsync(
            new GetEkipDetailsGrpcRequest { EkipId = ekipId.ToString("D") },
            headers: AuthHeaders(hostToken));
        Assert.Equal((int)EkipLifecycleStatus.Canceled, canceledDetails.LifecycleStatus);

        // Unused variable guard
        Assert.NotEqual(Guid.Empty, member1Id);
    }

    private static async Task<Guid> CreateEkipAsync(
        EkipGrpc.EkipGrpcClient ekipClient,
        string token,
        Guid cityId,
        int maxMembers)
    {
        var res = await ekipClient.CreateEkipAsync(new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Title = "Lifecycle Management Test Ekip",
            Description = "Testing cancel, leave, kick, capacity transitions, and group chat sync.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Social",
            CityId = cityId.ToString("D"),
            LocationName = "Cafe Park",
            AddressDetail = "45 Jordan Ave, Tehran",
            Latitude = 35.7500,
            Longitude = 51.4100,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = maxMembers,
            EventDateTimeUtc = DateTime.UtcNow.AddDays(3).ToString("O"),
            JoinDeadlineUtc = DateTime.UtcNow.AddDays(2).ToString("O"),
            DurationHours = 2.0,
            AllowedJoinTypes = { (int)EkipComposition.Solo },
            TargetGender = (int)EkipTargetGender.Any
        }, headers: AuthHeaders(token));

        return Guid.Parse(res.EkipId);
    }
}