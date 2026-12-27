using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.EkipApplication;
using Ekip.Api.Grpc.Messaging;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;
using Ekip.Domain.Enums.Messaging;
using Ekip.IntegrationTests.Infrastructure;
using Grpc.Core;
using Xunit;

namespace Ekip.IntegrationTests.Features.Ekip;

[Collection("IntegrationTests")]
public sealed class EkipMembersAndApplicationsGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task EkipMembers_Applications_Cancel_And_GroupConversation_FullFlow_ShouldSucceed()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var appClient = new EkipApplicationGrpc.EkipApplicationGrpcClient(channel);
        var messagingClient = new MessagingGrpc.MessagingGrpcClient(channel);

        var (hostId, hostToken) = await RegisterAndLoginTestUserAsync(userClient, "sub_a_host");
        var (applicant1Id, app1Token) = await RegisterAndLoginTestUserAsync(userClient, "sub_a_app1");
        var (_, app2Token) = await RegisterAndLoginTestUserAsync(userClient, "sub_a_app2");
        var (_, strangerToken) = await RegisterAndLoginTestUserAsync(userClient, "sub_a_stranger");
        var cityId = await GetOrCreateTestCityIdAsync();

        var privateEkipId = await CreateEkipAsync(ekipClient, hostToken, cityId, "Private Boardgame Night", isPrivate: true, maxMembers: 6);
        var publicEkipId = await CreateEkipAsync(ekipClient, hostToken, cityId, "Public Coffee Walk", isPrivate: false, maxMembers: 6);

        // 1. Public ekip members visible to stranger; private ekip only returns counts
        var publicMembers = await ekipClient.GetEkipMembersAsync(
            new GetEkipMembersGrpcRequest { EkipId = publicEkipId.ToString("D"), PageSize = 10 },
            headers: AuthHeaders(strangerToken));
        Assert.False(publicMembers.IsDetailsPrivate);
        Assert.True(publicMembers.CanViewMembers);
        Assert.Equal(1, publicMembers.ApprovedMembersCount);
        Assert.Single(publicMembers.Items);

        var privateMembersStranger = await ekipClient.GetEkipMembersAsync(
            new GetEkipMembersGrpcRequest { EkipId = privateEkipId.ToString("D"), PageSize = 10 },
            headers: AuthHeaders(strangerToken));
        Assert.True(privateMembersStranger.IsDetailsPrivate);
        Assert.False(privateMembersStranger.CanViewMembers);
        Assert.Equal(1, privateMembersStranger.ApprovedMembersCount);
        Assert.Equal(6, privateMembersStranger.MaxMembers);
        Assert.Empty(privateMembersStranger.Items);

        var privateMembersHost = await ekipClient.GetEkipMembersAsync(
            new GetEkipMembersGrpcRequest { EkipId = privateEkipId.ToString("D"), PageSize = 10 },
            headers: AuthHeaders(hostToken));
        Assert.True(privateMembersHost.CanViewMembers);
        Assert.Single(privateMembersHost.Items);

        // 2. Submit two applications to the private ekip
        var apply1 = await appClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = privateEkipId.ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Excited to join the boardgame night!"
        }, headers: AuthHeaders(app1Token));

        var apply2 = await appClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = privateEkipId.ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Would love to join too."
        }, headers: AuthHeaders(app2Token));

        // 3. Non-host cannot read ekip applications
        var unauthHostEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await appClient.GetEkipApplicationsAsync(
                new GetEkipApplicationsGrpcRequest { EkipId = privateEkipId.ToString("D"), PageSize = 10 },
                headers: AuthHeaders(strangerToken));
        });
        AssertRpcError(unauthHostEx, StatusCode.PermissionDenied, "APPLICATION.UNAUTHORIZED_HOST_ACTION");

        // Host sees both pending applications
        var hostApps = await appClient.GetEkipApplicationsAsync(
            new GetEkipApplicationsGrpcRequest
            {
                EkipId = privateEkipId.ToString("D"),
                StatusFilter = (int)EkipApplicationStatus.PendingHostApproval,
                PageSize = 10
            },
            headers: AuthHeaders(hostToken));
        Assert.Equal(2, hostApps.Items.Count);

        // 4. Unauthorized cancel must fail; applicant2 cancels own pending application
        var unauthCancelEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await appClient.CancelEkipApplicationAsync(
                new CancelEkipApplicationGrpcRequest { ApplicationId = apply2.ApplicationId },
                headers: AuthHeaders(app1Token));
        });
        AssertRpcError(unauthCancelEx, StatusCode.PermissionDenied, "APPLICATION.UNAUTHORIZED_APPLICANT_ACTION");

        var cancelRes = await appClient.CancelEkipApplicationAsync(
            new CancelEkipApplicationGrpcRequest { ApplicationId = apply2.ApplicationId },
            headers: AuthHeaders(app2Token));
        Assert.True(cancelRes.Success);

        var myCanceledApps = await appClient.GetMyEkipApplicationsAsync(
            new GetMyEkipApplicationsGrpcRequest
            {
                StatusFilter = (int)EkipApplicationStatus.Canceled,
                PageSize = 10
            },
            headers: AuthHeaders(app2Token));
        var canceledItem = Assert.Single(myCanceledApps.Items);
        Assert.Equal(apply2.ApplicationId, canceledItem.ApplicationId);
        Assert.Equal("Private Boardgame Night", canceledItem.EkipTitle);

        // 5. Approve applicant1 -> canceling an approved application must fail
        await appClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            ApplicationId = apply1.ApplicationId
        }, headers: AuthHeaders(hostToken));

        var cancelApprovedEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await appClient.CancelEkipApplicationAsync(
                new CancelEkipApplicationGrpcRequest { ApplicationId = apply1.ApplicationId },
                headers: AuthHeaders(app1Token));
        });
        AssertRpcError(cancelApprovedEx, StatusCode.FailedPrecondition, "APPLICATION.CANNOT_CANCEL_PROCESSED");

        // Approved member can now view members list of the private ekip
        var privateMembersApp1 = await ekipClient.GetEkipMembersAsync(
            new GetEkipMembersGrpcRequest { EkipId = privateEkipId.ToString("D"), PageSize = 10 },
            headers: AuthHeaders(app1Token));
        Assert.True(privateMembersApp1.CanViewMembers);
        Assert.Equal(2, privateMembersApp1.ApprovedMembersCount);
        Assert.Equal(2, privateMembersApp1.Items.Count);
        Assert.Contains(privateMembersApp1.Items, m => m.UserId == hostId.ToString("D"));
        Assert.Contains(privateMembersApp1.Items, m => m.UserId == applicant1Id.ToString("D"));

        // 6. Wait for group conversation sync; member gets it, stranger is denied
        var convReady = await WaitUntilAsync(async () =>
        {
            try
            {
                var conv = await messagingClient.GetEkipConversationAsync(
                    new GetEkipConversationGrpcRequest { EkipId = privateEkipId.ToString("D") },
                    headers: AuthHeaders(app1Token));
                return conv.ConversationType == (int)ConversationType.Group &&
                       conv.EkipId == privateEkipId.ToString("D");
            }
            catch (RpcException)
            {
                return false;
            }
        }, TimeSpan.FromSeconds(15));
        Assert.True(convReady, "Timed out waiting for ekip group conversation sync.");

        var strangerConvEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await messagingClient.GetEkipConversationAsync(
                new GetEkipConversationGrpcRequest { EkipId = privateEkipId.ToString("D") },
                headers: AuthHeaders(strangerToken));
        });
        AssertRpcError(strangerConvEx, StatusCode.FailedPrecondition, "MESSAGING.PARTICIPANT_NOT_ACTIVE");
    }

    private static async Task<Guid> CreateEkipAsync(
        EkipGrpc.EkipGrpcClient ekipClient,
        string token,
        Guid cityId,
        string title,
        bool isPrivate,
        int maxMembers)
    {
        var res = await ekipClient.CreateEkipAsync(new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Title = title,
            Description = "Meetup created for testing members, applications, and group chat endpoints.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Social",
            CityId = cityId.ToString("D"),
            LocationName = "Cafe Central",
            AddressDetail = "123 Valiasr Street, Tehran",
            Latitude = 35.7000,
            Longitude = 51.4000,
            IsDetailsPrivate = isPrivate,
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