using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.EkipApplication;
using Ekip.Api.Grpc.User;
using Ekip.Application.DTOs.Ekip;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Entities.Location;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.ValueObjects.Ekip;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using EkipEntity = Ekip.Domain.Entities.Ekip.Ekip;

namespace Ekip.IntegrationTests.Features.Ekip;

[Collection("IntegrationTests")]
public sealed class EkipFeedAndDetailsTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private async Task<Guid> CreateIsolatedCityAsync(string nativeName, string englishName, double lat, double lon)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
        var nowUtc = DateTime.UtcNow;

        var country = await db.Set<Country>().FirstOrDefaultAsync(c => c.IsoCode == "IR");
        if (country is null)
        {
            country = Country.Create("ایران", "Iran", "IR", "+98", "IRR", "Asia/Tehran", nowUtc).Value;
            db.Set<Country>().Add(country);
        }

        var province = Province.Create(country.Id, $"{nativeName}_Province", $"{englishName}_Province", nowUtc).Value;
        var center = GeoLocation.Create(lat, lon).Value;
        var city = City.Create(country.Id, province.Id, nativeName, englishName, center, nowUtc).Value;

        db.Set<Province>().Add(province);
        db.Set<City>().Add(city);
        await db.SaveChangesAsync();

        return city.Id;
    }

    private static async Task<Guid> CreateEkipHelperAsync(
        EkipGrpc.EkipGrpcClient ekipClient,
        string creatorToken,
        Guid cityId,
        string title,
        EkipCategory category,
        double lat,
        double lon,
        bool isPrivate,
        int eventDaysFromNow,
        bool isAutoAccept = false)
    {
        var nowUtc = DateTime.UtcNow;
        var req = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Title = title,
            Description = "Rigorous integration test ekip for feed and privacy masking.",
            Category = (int)category,
            SubCategory = "Meetup",
            CityId = cityId.ToString("D"),
            LocationName = "Public Venue Name",
            AddressDetail = "Secret Penthouse Apt 4B, Floor 9",
            Latitude = lat,
            Longitude = lon,
            IsDetailsPrivate = isPrivate,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = 6,
            EventDateTimeUtc = nowUtc.AddDays(eventDaysFromNow).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(eventDaysFromNow).AddHours(-2).ToString("O"),
            DurationHours = 2.0,
            TargetGender = (int)EkipTargetGender.Any,
            IsAutoAccept = isAutoAccept
        };
        req.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var res = await ekipClient.CreateEkipAsync(req, headers: AuthHeaders(creatorToken));
        return Guid.Parse(res.EkipId);
    }

    [Fact]
    public async Task GetEkipDetails_PrivacyMasking_ShouldHideExactLocationFromNonMembers_AndRevokeOnLeave()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var appClient = new EkipApplicationGrpc.EkipApplicationGrpcClient(channel);

        var cityId = await GetOrCreateTestCityIdAsync();
        var (_, hostToken) = await RegisterAndLoginTestUserAsync(userClient, "priv_host");
        var (_, strangerToken) = await RegisterAndLoginTestUserAsync(userClient, "priv_stranger");
        var (_, pendingToken) = await RegisterAndLoginTestUserAsync(userClient, "priv_pending");
        var (approvedId, approvedToken) = await RegisterAndLoginTestUserAsync(userClient, "priv_approved");

        const double exactLat = 35.7760;
        const double exactLon = 51.4110;

        var ekipId = await CreateEkipHelperAsync(
            ekipClient,
            hostToken,
            cityId,
            "Ultra Private Meetup",
            EkipCategory.Entertainment,
            exactLat,
            exactLon,
            isPrivate: true,
            eventDaysFromNow: 5,
            isAutoAccept: false);

        double publicLat;
        double publicLon;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var ekip = await db.Set<EkipEntity>().SingleAsync(e => e.Id == ekipId);
            publicLat = ekip.PublicMapPoint.Latitude;
            publicLon = ekip.PublicMapPoint.Longitude;
            Assert.NotEqual(exactLat, publicLat);
        }

        await appClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Pending user trying to peek."
        }, headers: AuthHeaders(pendingToken));

        var approvedAppId = (await appClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Approved member applying."
        }, headers: AuthHeaders(approvedToken))).ApplicationId;

        await appClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            ApplicationId = approvedAppId
        }, headers: AuthHeaders(hostToken));

        var guestView = await ekipClient.GetEkipDetailsAsync(new GetEkipDetailsGrpcRequest { EkipId = ekipId.ToString("D") });
        Assert.False(guestView.CanViewExactLocation);
        Assert.False(guestView.HasAddressDetail);
        Assert.Equal(publicLat, guestView.Latitude, 5);
        Assert.Equal(publicLon, guestView.Longitude, 5);

        var strangerView = await ekipClient.GetEkipDetailsAsync(
            new GetEkipDetailsGrpcRequest { EkipId = ekipId.ToString("D") },
            headers: AuthHeaders(strangerToken));
        Assert.False(strangerView.CanViewExactLocation);
        Assert.False(strangerView.HasAddressDetail);
        Assert.Equal(publicLat, strangerView.Latitude, 5);
        Assert.Equal(publicLon, strangerView.Longitude, 5);

        var pendingView = await ekipClient.GetEkipDetailsAsync(
            new GetEkipDetailsGrpcRequest { EkipId = ekipId.ToString("D") },
            headers: AuthHeaders(pendingToken));
        Assert.False(pendingView.CanViewExactLocation);
        Assert.False(pendingView.HasAddressDetail);
        Assert.Equal(publicLat, pendingView.Latitude, 5);

        var hostView = await ekipClient.GetEkipDetailsAsync(
            new GetEkipDetailsGrpcRequest { EkipId = ekipId.ToString("D") },
            headers: AuthHeaders(hostToken));
        Assert.True(hostView.CanViewExactLocation);
        Assert.Equal("Secret Penthouse Apt 4B, Floor 9", hostView.AddressDetail);
        Assert.Equal(exactLat, hostView.Latitude, 5);
        Assert.Equal(exactLon, hostView.Longitude, 5);

        var memberView = await ekipClient.GetEkipDetailsAsync(
            new GetEkipDetailsGrpcRequest { EkipId = ekipId.ToString("D") },
            headers: AuthHeaders(approvedToken));
        Assert.True(memberView.CanViewExactLocation);
        Assert.Equal("Secret Penthouse Apt 4B, Floor 9", memberView.AddressDetail);
        Assert.Equal(exactLat, memberView.Latitude, 5);
        Assert.Equal(exactLon, memberView.Longitude, 5);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var ekip = await db.Set<EkipEntity>().SingleAsync(e => e.Id == ekipId);
            var member = await db.Set<EkipMember>().SingleAsync(m => m.EkipId == ekipId && m.UserId == approvedId);

            Assert.True(member.Leave(ekip.JoinDeadlineUtc, DateTime.UtcNow).IsSuccess);
            await uow.SaveChangesAsync();
        }

        var leftMemberView = await ekipClient.GetEkipDetailsAsync(
            new GetEkipDetailsGrpcRequest { EkipId = ekipId.ToString("D") },
            headers: AuthHeaders(approvedToken));
        Assert.False(leftMemberView.CanViewExactLocation);
        Assert.False(leftMemberView.HasAddressDetail);
        Assert.Equal(publicLat, leftMemberView.Latitude, 5);
        Assert.Equal(publicLon, leftMemberView.Longitude, 5);
    }

    [Fact]
    public async Task GetEkipFeed_ModerationGate_SpatialRadius_CategoryFilter_And_CompositeCursorPagination_ShouldBeExact()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);

        const double viewerLat = 29.5918;
        const double viewerLon = 52.5837;
        var shirazCityId = await CreateIsolatedCityAsync("شیراز", "Shiraz", viewerLat, viewerLon);

        var (_, host1Token) = await RegisterAndLoginTestUserAsync(userClient, "feed_h1");
        var (_, host2Token) = await RegisterAndLoginTestUserAsync(userClient, "feed_h2");
        var (_, host3Token) = await RegisterAndLoginTestUserAsync(userClient, "feed_h3");

        var unmoderatedId = await CreateEkipHelperAsync(ekipClient, host1Token, shirazCityId, "Pending AI Ekip toxic-escalate", EkipCategory.Entertainment, 29.5920, 52.5837, false, 2);
        var rejectedId = await CreateEkipHelperAsync(ekipClient, host1Token, shirazCityId, "Rejected Ekip toxic-reject", EkipCategory.Entertainment, 29.5920, 52.5837, false, 2);
        var expiredId = await CreateEkipHelperAsync(ekipClient, host1Token, shirazCityId, "Expired Deadline Ekip", EkipCategory.Entertainment, 29.5920, 52.5837, false, 2);

        var nearPrivateId = await CreateEkipHelperAsync(ekipClient, host2Token, shirazCityId, "Near Private Meetup", EkipCategory.Entertainment, 29.5938, 52.5837, true, 2);
        var midEducationId = await CreateEkipHelperAsync(ekipClient, host2Token, shirazCityId, "Mid Education Meetup", EkipCategory.Education, 29.6026, 52.5837, false, 3);
        var outerRadiusId = await CreateEkipHelperAsync(ekipClient, host2Token, shirazCityId, "Outer 2.8km Meetup", EkipCategory.Entertainment, 29.6170, 52.5837, false, 4);
        var far15KmId = await CreateEkipHelperAsync(ekipClient, host3Token, shirazCityId, "Far 15km Meetup", EkipCategory.Entertainment, 29.7270, 52.5837, false, 5);

        var moderated = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var pendingCount = await db.Set<EkipEntity>()
                .CountAsync(e =>
                    (e.Id == unmoderatedId || e.Id == rejectedId) &&
                    e.ModerationStatus == EkipModerationStatus.PendingByAI);
            return pendingCount == 0;
        }, TimeSpan.FromSeconds(15));
        Assert.True(moderated, "Timed out waiting for EkipTextModerationConsumer.");

        var nowUtc = DateTime.UtcNow;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var ekipsToApprove = await db.Set<EkipEntity>()
                .Where(e => e.Id == expiredId || e.Id == nearPrivateId || e.Id == midEducationId || e.Id == outerRadiusId || e.Id == far15KmId)
                .ToListAsync();

            foreach (var e in ekipsToApprove)
                Assert.True(e.ApproveModeration(nowUtc).IsSuccess);

            var rejectedEkip = await db.Set<EkipEntity>().SingleAsync(e => e.Id == rejectedId);
            Assert.True(rejectedEkip.RejectModeration("Spam content", nowUtc).IsSuccess);

            await uow.SaveChangesAsync();

            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE ekip SET join_deadline_utc = {nowUtc.AddMinutes(-5)} WHERE id = {expiredId}");
        }

        var cityPage1 = await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
        {
            CityId = shirazCityId.ToString("D"),
            PageSize = 2
        });
        Assert.Equal(2, cityPage1.Items.Count);
        Assert.True(cityPage1.HasMore);
        Assert.True(cityPage1.HasNextCursor);

        var cityPage2 = await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
        {
            CityId = shirazCityId.ToString("D"),
            Cursor = cityPage1.NextCursor,
            PageSize = 2
        });
        Assert.Equal(2, cityPage2.Items.Count);
        Assert.False(cityPage2.HasMore);
        Assert.False(cityPage2.HasNextCursor);

        var allCityIds = cityPage1.Items.Concat(cityPage2.Items).Select(i => Guid.Parse(i.Id)).ToList();
        Assert.Equal([nearPrivateId, midEducationId, outerRadiusId, far15KmId], allCityIds);
        Assert.DoesNotContain(unmoderatedId, allCityIds);
        Assert.DoesNotContain(rejectedId, allCityIds);
        Assert.DoesNotContain(expiredId, allCityIds);

        var nearItem = cityPage1.Items.First(i => Guid.Parse(i.Id) == nearPrivateId);
        Assert.NotEqual(29.5938, nearItem.PublicLatitude);

        var spatialPage1 = await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
        {
            CityId = shirazCityId.ToString("D"),
            ViewerLatitude = viewerLat,
            ViewerLongitude = viewerLon,
            RadiusMeters = 5000.0,
            PageSize = 2
        });
        Assert.Equal(2, spatialPage1.Items.Count);
        Assert.True(spatialPage1.HasMore);
        Assert.True(spatialPage1.Items[0].DistanceMeters < spatialPage1.Items[1].DistanceMeters);

        var spatialPage2 = await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
        {
            CityId = shirazCityId.ToString("D"),
            ViewerLatitude = viewerLat,
            ViewerLongitude = viewerLon,
            RadiusMeters = 5000.0,
            Cursor = spatialPage1.NextCursor,
            PageSize = 2
        });
        Assert.Single(spatialPage2.Items);
        Assert.False(spatialPage2.HasMore);
        Assert.True(spatialPage1.Items[1].DistanceMeters < spatialPage2.Items[0].DistanceMeters);

        var allSpatialIds = spatialPage1.Items.Concat(spatialPage2.Items).Select(i => Guid.Parse(i.Id)).ToList();
        Assert.Equal([nearPrivateId, midEducationId, outerRadiusId], allSpatialIds);
        Assert.DoesNotContain(far15KmId, allSpatialIds);

        var eduFeed = await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
        {
            CityId = shirazCityId.ToString("D"),
            Category = (int)EkipCategory.Education,
            ViewerLatitude = viewerLat,
            ViewerLongitude = viewerLon,
            RadiusMeters = 5000.0,
            PageSize = 10
        });
        var singleEdu = Assert.Single(eduFeed.Items);
        Assert.Equal(midEducationId.ToString("D"), singleEdu.Id);
    }

    [Fact]
    public async Task GetEkipFeed_And_Details_WithTamperedCursorsAndInvalidInputs_ShouldRejectAtGateWith400()
    {
        using var channel = CreateGrpcChannel();
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var validCityId = Guid.CreateVersion7().ToString("D");

        var garbageEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
            {
                CityId = validCityId,
                Cursor = "tampered-garbage-cursor",
                PageSize = 10
            });
        });
        AssertRpcError(garbageEx, StatusCode.InvalidArgument, "EKIP.INVALID_CURSOR");

        var dosEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
            {
                CityId = validCityId,
                Cursor = new string('A', 600),
                PageSize = 10
            });
        });
        AssertRpcError(dosEx, StatusCode.InvalidArgument, "EKIP.INVALID_CURSOR");

        var emptyJsonEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
            {
                CityId = validCityId,
                Cursor = "e30",
                PageSize = 10
            });
        });
        AssertRpcError(emptyJsonEx, StatusCode.InvalidArgument, "EKIP.INVALID_CURSOR");

        var cityCursor = CursorCodec.EncodeComposite(new EkipCityFeedCursor(DateTime.UtcNow, Guid.CreateVersion7()));
        var mismatchCursorEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
            {
                CityId = validCityId,
                ViewerLatitude = 35.7,
                ViewerLongitude = 51.4,
                RadiusMeters = 5000,
                Cursor = cityCursor,
                PageSize = 10
            });
        });
        AssertRpcError(mismatchCursorEx, StatusCode.InvalidArgument, "EKIP.INVALID_CURSOR");

        var partialSpatialEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
            {
                CityId = validCityId,
                ViewerLatitude = 35.7,
                PageSize = 10
            });
        });
        AssertRpcError(partialSpatialEx, StatusCode.InvalidArgument, "EKIP.INVALID_SPATIAL_QUERY");

        var badRadiusEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
            {
                CityId = validCityId,
                ViewerLatitude = 35.7,
                ViewerLongitude = 51.4,
                RadiusMeters = 50,
                PageSize = 10
            });
        });
        AssertRpcError(badRadiusEx, StatusCode.InvalidArgument, "EKIP.INVALID_SEARCH_RADIUS");

        var badPageSizeEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.GetEkipFeedAsync(new GetEkipFeedGrpcRequest
            {
                CityId = validCityId,
                PageSize = 0
            });
        });
        AssertRpcError(badPageSizeEx, StatusCode.InvalidArgument, "EKIP.INVALID_PAGE_SIZE");

        var badDetailsIdEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.GetEkipDetailsAsync(new GetEkipDetailsGrpcRequest { EkipId = "bad-id" });
        });
        AssertRpcError(badDetailsIdEx, StatusCode.InvalidArgument, "EKIP.INVALID_EKIP_ID");

        var notFoundDetailsEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.GetEkipDetailsAsync(new GetEkipDetailsGrpcRequest
            {
                EkipId = Guid.CreateVersion7().ToString("D")
            });
        });
        AssertRpcError(notFoundDetailsEx, StatusCode.NotFound, "EKIP.NOT_FOUND");
    }
}