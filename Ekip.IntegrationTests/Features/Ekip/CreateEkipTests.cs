using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using EkipEntity = Ekip.Domain.Entities.Ekip.Ekip;

namespace Ekip.IntegrationTests.Features.Ekip;

[Collection("IntegrationTests")]
public sealed class CreateEkipTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task CreateEkip_SpatialJitter_HostMembership_Idempotency_And_Quota_ShouldSucceed()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);

        var nowUtc = DateTime.UtcNow;
        var cityId = await GetOrCreateTestCityIdAsync();
        var (creatorId, creatorToken) = await RegisterAndLoginTestUserAsync(userClient, "ekip_creator");

        var ekipIdempotencyKey = Guid.CreateVersion7().ToString("D");
        const double exactLat = 35.7760;
        const double exactLon = 51.4110;

        var createRequest = new CreateEkipGrpcRequest
        {
            IdempotencyKey = ekipIdempotencyKey,
            Title = "Strategic Boardgame Night in Tehran",
            Description = "Join us for an intense strategic boardgame session at Mellat Park!",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Boardgames",
            CityId = cityId.ToString("D"),
            LocationName = "Mellat Park Cafe",
            AddressDetail = "Valiasr Ave, Near Mellat Park Main Gate, Cafe 2nd Floor",
            Latitude = exactLat,
            Longitude = exactLon,
            IsDetailsPrivate = true,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = 6,
            EventDateTimeUtc = nowUtc.AddDays(7).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(5).ToString("O"),
            DurationHours = 3.0,
            TargetGender = (int)EkipTargetGender.Any,
            PremiumOnly = false,
            IsAutoAccept = false
        };

        createRequest.AllowedJoinTypes.Add((int)EkipComposition.Solo);
        createRequest.AllowedJoinTypes.Add((int)EkipComposition.Couple);
        createRequest.Tags.AddRange(["boardgames", "strategy", "fun"]);

        var createResponse1 = await ekipClient.CreateEkipAsync(createRequest, headers: AuthHeaders(creatorToken));
        var ekipId = Guid.Parse(createResponse1.EkipId);

        var createResponse2 = await ekipClient.CreateEkipAsync(createRequest, headers: AuthHeaders(creatorToken));
        Assert.Equal(createResponse1.EkipId, createResponse2.EkipId);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

            var ekip = await db.Set<EkipEntity>().SingleAsync(e => e.Id == ekipId);
            Assert.Equal(creatorId, ekip.CreatorId);
            Assert.Equal(EkipLifecycleStatus.Published, ekip.LifecycleStatus);
            Assert.Equal(1, ekip.ApprovedMembersCount);
            Assert.True(ekip.IsDetailsPrivate);
            Assert.Equal(3.0, ekip.DurationHours);

            Assert.Equal(exactLat, ekip.ExactLocationPoint.Latitude);
            Assert.Equal(exactLon, ekip.ExactLocationPoint.Longitude);
            Assert.NotEqual(ekip.ExactLocationPoint, ekip.PublicMapPoint);

            var jitterDistanceMeters = ekip.ExactLocationPoint.DistanceInMetersTo(ekip.PublicMapPoint);
            Assert.InRange(jitterDistanceMeters, 290.0, 510.0);

            var hostMember = await db.Set<EkipMember>().SingleAsync(m => m.EkipId == ekipId && m.UserId == creatorId);
            Assert.Equal(EkipRole.Host, hostMember.Role);
            Assert.Equal(EkipMembershipStatus.Active, hostMember.MembershipStatus);
            Assert.Equal(AttendanceStatus.Registered, hostMember.AttendanceStatus);
            Assert.Null(hostMember.ApplicationId);
        }

        var req2 = createRequest.Clone();
        req2.IdempotencyKey = Guid.CreateVersion7().ToString("D");
        req2.Title = "Second Active Ekip";
        await ekipClient.CreateEkipAsync(req2, headers: AuthHeaders(creatorToken));

        var req3 = createRequest.Clone();
        req3.IdempotencyKey = Guid.CreateVersion7().ToString("D");
        req3.Title = "Third Active Ekip";
        await ekipClient.CreateEkipAsync(req3, headers: AuthHeaders(creatorToken));

        var req4 = createRequest.Clone();
        req4.IdempotencyKey = Guid.CreateVersion7().ToString("D");
        req4.Title = "Fourth Over-Limit Ekip";

        var quotaException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CreateEkipAsync(req4, headers: AuthHeaders(creatorToken));
        });

        AssertRpcError(quotaException, StatusCode.FailedPrecondition, "EKIP.MAX_ACTIVE_LIMIT_REACHED");
    }

    [Theory]
    [InlineData("Past Event Date", -1, 5, 2, 6, 2.0, "EKIP.EVENT_MUST_BE_IN_FUTURE", StatusCode.InvalidArgument)]
    [InlineData("Invalid Join Deadline", 5, 6, 2, 6, 2.0, "EKIP.INVALID_JOIN_DEADLINE", StatusCode.InvalidArgument)]
    [InlineData("Capacity Below 2", 5, 2, 1, 6, 2.0, "EKIP.INVALID_MIN_MEMBERS", StatusCode.InvalidArgument)]
    [InlineData("Invalid Duration Zero", 5, 2, 2, 6, 0.0, "EKIP.INVALID_DURATION_HOURS", StatusCode.InvalidArgument)]
    public async Task CreateEkip_WithInvalidBusinessRules_ShouldFailWithStructuredValidationErrors(
        string title,
        int eventDaysOffset,
        int deadlineDaysOffset,
        int minMembers,
        int maxMembers,
        double durationHours,
        string expectedErrorCode,
        StatusCode expectedStatusCode)
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var nowUtc = DateTime.UtcNow;

        var validCityId = await GetOrCreateTestCityIdAsync();
        var (_, token) = await RegisterAndLoginTestUserAsync(userClient, "ekip_rule");

        var request = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Title = title,
            Description = "Testing boundary validation rules in integration tests.",
            Category = (int)EkipCategory.Education,
            SubCategory = "Workshops",
            CityId = validCityId.ToString("D"),
            LocationName = "Test Library",
            AddressDetail = "Main Street, Building 4",
            Latitude = 35.7000,
            Longitude = 51.4000,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = minMembers,
            MaxMembers = maxMembers,
            DurationHours = durationHours,
            EventDateTimeUtc = nowUtc.AddDays(eventDaysOffset).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(deadlineDaysOffset).ToString("O"),
            TargetGender = (int)EkipTargetGender.Any
        };

        request.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CreateEkipAsync(request, headers: AuthHeaders(token));
        });

        AssertRpcError(exception, expectedStatusCode, expectedErrorCode);
    }

    [Fact]
    public async Task CreateEkip_WithoutAuth_OrWithMalformedGuids_ShouldRejectProperly()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var nowUtc = DateTime.UtcNow;

        var request = new CreateEkipGrpcRequest
        {
            IdempotencyKey = "bad-key",
            Title = "Valid Title Here",
            Description = "Valid long description for testing validation gate.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Boardgames",
            CityId = "not-a-guid",
            LocationName = "Test Cafe",
            AddressDetail = "Main Street, No 10",
            Latitude = 35.7000,
            Longitude = 51.4000,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = 5,
            DurationHours = 2.0,
            EventDateTimeUtc = nowUtc.AddDays(3).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(2).ToString("O"),
            TargetGender = (int)EkipTargetGender.Any
        };
        request.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var unauthEx = await Assert.ThrowsAsync<RpcException>(async () => await ekipClient.CreateEkipAsync(request));
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);

        var (_, token) = await RegisterAndLoginTestUserAsync(userClient, "ekip_badguid");
        var ex = await Assert.ThrowsAsync<RpcException>(async () =>
            await ekipClient.CreateEkipAsync(request, headers: AuthHeaders(token)));

        AssertRpcError(ex, StatusCode.InvalidArgument, "EKIP.INVALID_CITY_ID");
        AssertRpcError(ex, StatusCode.InvalidArgument, "EKIP.INVALID_IDEMPOTENCY_KEY");
    }
}