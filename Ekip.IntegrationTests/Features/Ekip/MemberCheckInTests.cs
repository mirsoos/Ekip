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

namespace Ekip.IntegrationTests.Features.Ekip;

[Collection("IntegrationTests")]
public sealed class MemberCheckInTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task MemberGpsCheckIn_WithinRadiusAndTimeWindow_ShouldSucceed_AndRejectWhenOutOfRangeOrTime()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);

        var nowUtc = DateTime.UtcNow;
        var cityId = await GetOrCreateTestCityIdAsync();
        var (hostId, hostToken) = await RegisterAndLoginTestUserAsync(userClient, "checkin_host");

        const double exactLat = 35.7760;
        const double exactLon = 51.4110;
        var createRequest = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Title = "GPS CheckIn Verification Meetup",
            Description = "Testing physical presence check-in with GPS and time windows.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Sports",
            CityId = cityId.ToString("D"),
            LocationName = "Mellat Park Track",
            AddressDetail = "Near Central Lake",
            Latitude = exactLat,
            Longitude = exactLon,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = 5,
            EventDateTimeUtc = nowUtc.AddDays(2).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(1).ToString("O"),
            DurationHours = 2.0,
            TargetGender = (int)EkipTargetGender.Any,
            PremiumOnly = false,
            IsAutoAccept = false
        };
        createRequest.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var ekipResponse = await ekipClient.CreateEkipAsync(createRequest, headers: AuthHeaders(hostToken));
        var ekipId = Guid.Parse(ekipResponse.EkipId);

        var unauthEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                Latitude = exactLat,
                Longitude = exactLon
            });
        });
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);

        var prematureException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                Latitude = exactLat,
                Longitude = exactLon
            }, headers: AuthHeaders(hostToken));
        });
        AssertRpcError(prematureException, StatusCode.InvalidArgument, "EKIP.CHECK_IN_TIME_WINDOW_INVALID");

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE ekip SET event_date_time_utc = {nowUtc.AddHours(-1)} WHERE id = {ekipId}");
        }

        var outOfRangeException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                Latitude = 35.7950,
                Longitude = 51.4350
            }, headers: AuthHeaders(hostToken));
        });
        AssertRpcError(outOfRangeException, StatusCode.InvalidArgument, "EKIP.CHECK_IN_LOCATION_OUT_OF_RANGE");

        const double nearbyLat = 35.7763;
        const double nearbyLon = 51.4113;
        var checkInResponse = await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            Latitude = nearbyLat,
            Longitude = nearbyLon
        }, headers: AuthHeaders(hostToken));
        Assert.True(checkInResponse.Success);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var hostMember = await db.Set<EkipMember>().SingleAsync(m => m.EkipId == ekipId && m.UserId == hostId);
            Assert.Equal(AttendanceStatus.CheckedIn, hostMember.AttendanceStatus);
            Assert.NotNull(hostMember.CheckInAtUtc);
            Assert.NotNull(hostMember.CheckInLocation);
            Assert.Equal(Math.Round(nearbyLat, 6), hostMember.CheckInLocation.Latitude);
            Assert.Equal(Math.Round(nearbyLon, 6), hostMember.CheckInLocation.Longitude);
        }

        var duplicateException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                Latitude = nearbyLat,
                Longitude = nearbyLon
            }, headers: AuthHeaders(hostToken));
        });
        AssertRpcError(duplicateException, StatusCode.FailedPrecondition, "EKIP.MEMBER_ALREADY_CHECKED_IN");
    }
}