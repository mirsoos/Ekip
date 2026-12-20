using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Enums.Ekip;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.Ekip;

[Collection("IntegrationTests")]
public sealed class UserEkipsGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task GetUserEkips_Should_EnforceOwnerPrivacy_FilterByRole_And_PaginateByCursor()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);

        var (hostId, hostToken) = await RegisterAndLoginTestUserAsync(userClient, "user_ekips_host");
        var (_, viewerToken) = await RegisterAndLoginTestUserAsync(userClient, "user_ekips_viewer");
        var cityId = await GetOrCreateTestCityIdAsync();

        // Trigger deterministic escalation so both ekips stay hidden from other viewers until approved
        var ekip1Id = await CreateSampleEkipAsync(ekipClient, hostToken, cityId, "Coffee Meetup 1 toxic-escalate");
        var ekip2Id = await CreateSampleEkipAsync(ekipClient, hostToken, cityId, "Coffee Meetup 2 toxic-escalate");

        var escalated = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var count = await db.Set<Domain.Entities.Ekip.Ekip>()
                .CountAsync(e =>
                    (e.Id == ekip1Id || e.Id == ekip2Id) &&
                    e.ModerationStatus == EkipModerationStatus.EscalatedToAdmin);
            return count == 2;
        }, TimeSpan.FromSeconds(15));
        Assert.True(escalated, "Timed out waiting for EkipTextModerationConsumer.");

        // 1. Owner sees both EscalatedToAdmin ekips
        var ownerList = await ekipClient.GetUserEkipsAsync(new GetUserEkipsGrpcRequest
        {
            TargetUserId = hostId.ToString("D"),
            PageSize = 10
        }, headers: AuthHeaders(hostToken));

        Assert.Equal(2, ownerList.Items.Count);
        Assert.All(ownerList.Items, item =>
        {
            Assert.Equal((int)EkipRole.Host, item.MemberRole);
            Assert.Equal((int)EkipModerationStatus.EscalatedToAdmin, item.ModerationStatus);
        });

        // 2. Other viewer does NOT see unapproved ekips
        var viewerBeforeApprove = await ekipClient.GetUserEkipsAsync(new GetUserEkipsGrpcRequest
        {
            TargetUserId = hostId.ToString("D"),
            PageSize = 10
        }, headers: AuthHeaders(viewerToken));

        Assert.Empty(viewerBeforeApprove.Items);

        // 3. Approve both ekips -> other viewer now sees them with Keyset pagination
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE ekip SET moderation_status = {(int)EkipModerationStatus.Approved} WHERE id IN ({ekip1Id}, {ekip2Id})");
        }

        var page1 = await ekipClient.GetUserEkipsAsync(new GetUserEkipsGrpcRequest
        {
            TargetUserId = hostId.ToString("D"),
            RoleFilter = (int)EkipRole.Host,
            PageSize = 1
        }, headers: AuthHeaders(viewerToken));

        var firstItem = Assert.Single(page1.Items);
        Assert.True(page1.HasMore);
        Assert.True(page1.HasNextCursor);

        var page2 = await ekipClient.GetUserEkipsAsync(new GetUserEkipsGrpcRequest
        {
            TargetUserId = hostId.ToString("D"),
            RoleFilter = (int)EkipRole.Host,
            Cursor = page1.NextCursor,
            PageSize = 1
        }, headers: AuthHeaders(viewerToken));

        var secondItem = Assert.Single(page2.Items);
        Assert.False(page2.HasMore);
        Assert.NotEqual(firstItem.EkipId, secondItem.EkipId);

        // 4. Filtering by Participant returns empty for host-only user
        var participantOnly = await ekipClient.GetUserEkipsAsync(new GetUserEkipsGrpcRequest
        {
            TargetUserId = hostId.ToString("D"),
            RoleFilter = (int)EkipRole.Participant,
            PageSize = 10
        }, headers: AuthHeaders(hostToken));

        Assert.Empty(participantOnly.Items);
    }

    private static async Task<Guid> CreateSampleEkipAsync(
        EkipGrpc.EkipGrpcClient ekipClient,
        string token,
        Guid cityId,
        string title)
    {
        var eventTime = DateTime.UtcNow.AddDays(3);
        var deadline = DateTime.UtcNow.AddDays(2);

        var res = await ekipClient.CreateEkipAsync(new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Title = title,
            Description = "A fun meetup to test user ekips query pagination and privacy.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Coffee",
            CityId = cityId.ToString("D"),
            LocationName = "Cafe Test",
            AddressDetail = "123 Valiasr Street, Tehran",
            Latitude = 35.7000,
            Longitude = 51.4000,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = 6,
            EventDateTimeUtc = eventTime.ToString("O"),
            JoinDeadlineUtc = deadline.ToString("O"),
            DurationHours = 2.0,
            AllowedJoinTypes = { (int)EkipComposition.Solo },
            TargetGender = (int)EkipTargetGender.Any
        }, headers: AuthHeaders(token));

        return Guid.Parse(res.EkipId);
    }
}