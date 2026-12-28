using Ekip.Api.Grpc.Admin;
using Ekip.Api.Grpc.Bookmark;
using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.Location;
using Ekip.Api.Grpc.Trend;
using Ekip.Api.Grpc.User;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.Trend;
using Ekip.Domain.Enums.User;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.Discovery;

[Collection("IntegrationTests")]
public sealed class BookmarkAndTrendTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private async Task<string> CreatePublishedEkipAsync(
         EkipGrpc.EkipGrpcClient ekipClient,
         string creatorToken,
         string cityId,
         string title,
         string subCategory,
         string locationName,
         params string[] tags)
    {
        var eventStart = DateTime.UtcNow.AddDays(3);
        var joinDeadline = DateTime.UtcNow.AddDays(2);

        var req = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Title = title,
            Description = "A fun and welcoming meetup for everyone interested in this topic.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = subCategory,
            CityId = cityId,
            Latitude = 35.7000,
            Longitude = 51.4000,
            LocationName = locationName,
            AddressDetail = "Valiasr St, Tehran, No 100",
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = 6,
            DurationHours = 3.0,
            EventDateTimeUtc = eventStart.ToString("O"),
            JoinDeadlineUtc = joinDeadline.ToString("O"),
            TargetGender = (int)EkipTargetGender.Any,
            IsAutoAccept = true
        };
        req.AllowedJoinTypes.Add((int)EkipComposition.Solo);
        req.Tags.AddRange(tags);

        var resp = await ekipClient.CreateEkipAsync(req, headers: AuthHeaders(creatorToken));

        var ekipGuid = Guid.Parse(resp.EkipId);
        var approved = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            return await db.Ekips.AsNoTracking().AnyAsync(e => e.Id == ekipGuid && e.ModerationStatus == EkipModerationStatus.Approved);
        }, TimeSpan.FromSeconds(15));
        Assert.True(approved, $"Timed out waiting for moderation approval of Ekip {ekipGuid}.");

        return resp.EkipId;
    }

    [Fact]
    public async Task SavedEkips_Save_Idempotency_KeysetPagination_And_Unsave_ShouldWork()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var bookmarkClient = new BookmarkGrpc.BookmarkGrpcClient(channel);

        var unauthEx = await Assert.ThrowsAsync<RpcException>(async () =>
            await bookmarkClient.GetMySavedEkipsAsync(new GetMySavedEkipsGrpcRequest { PageSize = 10 }));
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);

        var (_, hostToken) = await RegisterAndLoginTestUserAsync(userClient, "bm_host");
        var (_, viewerToken) = await RegisterAndLoginTestUserAsync(userClient, "bm_view");
        var cityId = (await GetOrCreateTestCityIdAsync()).ToString("D");

        var ekip1Id = await CreatePublishedEkipAsync(ekipClient, hostToken, cityId, "Coffee Meetup 1", "Coffee", "Cafe A", "coffee");
        var ekip2Id = await CreatePublishedEkipAsync(ekipClient, hostToken, cityId, "Boardgame Night 2", "Boardgames", "Cafe B", "catan");
        var ekip3Id = await CreatePublishedEkipAsync(ekipClient, hostToken, cityId, "Hiking Trip 3", "Hiking", "Tochal", "nature");

        // Save 3 ekips (verify SaveEkip is idempotent)
        var save1First = await bookmarkClient.SaveEkipAsync(
            new SaveEkipGrpcRequest { EkipId = ekip1Id },
            headers: AuthHeaders(viewerToken));
        var save1Replay = await bookmarkClient.SaveEkipAsync(
            new SaveEkipGrpcRequest { EkipId = ekip1Id },
            headers: AuthHeaders(viewerToken));
        Assert.Equal(save1First.BookmarkId, save1Replay.BookmarkId);

        await bookmarkClient.SaveEkipAsync(new SaveEkipGrpcRequest { EkipId = ekip2Id }, headers: AuthHeaders(viewerToken));
        await bookmarkClient.SaveEkipAsync(new SaveEkipGrpcRequest { EkipId = ekip3Id }, headers: AuthHeaders(viewerToken));

        // Keyset pagination (PageSize = 2) -> newest bookmark first (ekip3, ekip2, then ekip1)
        var page1 = await bookmarkClient.GetMySavedEkipsAsync(
            new GetMySavedEkipsGrpcRequest { PageSize = 2 },
            headers: AuthHeaders(viewerToken));

        Assert.Equal(2, page1.Items.Count);
        Assert.True(page1.HasMore);
        Assert.Equal(ekip3Id, page1.Items[0].Ekip.Id);
        Assert.Equal(ekip2Id, page1.Items[1].Ekip.Id);

        var page2 = await bookmarkClient.GetMySavedEkipsAsync(
            new GetMySavedEkipsGrpcRequest { PageSize = 2, Cursor = page1.NextCursor },
            headers: AuthHeaders(viewerToken));

        var lastItem = Assert.Single(page2.Items);
        Assert.False(page2.HasMore);
        Assert.Equal(ekip1Id, lastItem.Ekip.Id);

        // Unsave ekip2 (and verify Unsave is idempotent)
        var unsaveResp = await bookmarkClient.UnsaveEkipAsync(
            new UnsaveEkipGrpcRequest { EkipId = ekip2Id },
            headers: AuthHeaders(viewerToken));
        Assert.True(unsaveResp.Success);

        var unsaveReplay = await bookmarkClient.UnsaveEkipAsync(
            new UnsaveEkipGrpcRequest { EkipId = ekip2Id },
            headers: AuthHeaders(viewerToken));
        Assert.True(unsaveReplay.Success);

        var afterUnsave = await bookmarkClient.GetMySavedEkipsAsync(
            new GetMySavedEkipsGrpcRequest { PageSize = 10 },
            headers: AuthHeaders(viewerToken));
        Assert.Equal(2, afterUnsave.Items.Count);
        Assert.DoesNotContain(afterUnsave.Items, x => x.Ekip.Id == ekip2Id);
    }

    [Fact]
    public async Task Trends_SearchRedisBuffer_FlushAndCalculation_And_CachedReads_ShouldWorkEndToEnd()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var locationClient = new LocationGrpc.LocationGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var trendClient = new TrendGrpc.TrendGrpcClient(channel);

        var (_, hostToken) = await RegisterAndLoginTestUserAsync(userClient, "trd_host");
        var (_, commercialToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.CommercialAgent, "10.50.0.1");
        var (_, moderatorToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.Moderator, "10.50.0.2");

        // Create an isolated city (JP) so trends are unaffected by other tests
        var countryResp = await locationClient.CreateCountryAsync(new CreateCountryGrpcRequest
        {
            NativeName = "日本",
            EnglishName = "Japan",
            IsoCode = "JP",
            PhonePrefix = "+81",
            CurrencyCode = "JPY",
            DefaultTimeZoneId = "Asia/Tokyo",
            IsActive = true
        }, headers: AuthHeaders(commercialToken));
        var provResp = await locationClient.CreateProvinceAsync(new CreateProvinceGrpcRequest
        {
            CountryId = countryResp.CountryId,
            NativeName = "Tokyo Prefecture",
            EnglishName = "Tokyo Prefecture",
            IsActive = true
        }, headers: AuthHeaders(commercialToken));
        var cityResp = await locationClient.CreateCityAsync(new CreateCityGrpcRequest
        {
            CountryId = countryResp.CountryId,
            ProvinceId = provResp.ProvinceId,
            NativeName = "Tokyo",
            EnglishName = "Tokyo",
            Latitude = 35.6762,
            Longitude = 139.6503,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));
        var cityId = cityResp.CityId;

        // 1. Create approved ekips in the isolated city
        await CreatePublishedEkipAsync(ekipClient, hostToken, cityId, "Espresso Tasting", "Coffee", "Roastery Cafe", "padel", "specialty");
        await CreatePublishedEkipAsync(ekipClient, hostToken, cityId, "Latte Art Session", "Coffee", "Roastery Cafe", "espresso");
        await CreatePublishedEkipAsync(ekipClient, hostToken, cityId, "Padel Match", "Sports", "Club Arena", "padel");

        // 2. Log search queries (anonymous & fast Redis O(1) aggregation without direct DB writes)
        for (var i = 0; i < 4; i++)
        {
            await trendClient.LogSearchQueryAsync(new LogSearchQueryGrpcRequest
            {
                CityId = cityId,
                Query = "  Padel  ",
                ResultsCount = 3
            });
        }

        await trendClient.LogSearchQueryAsync(new LogSearchQueryGrpcRequest
        {
            CityId = cityId,
            Query = "espresso",
            ResultsCount = 2
        });

        // Zero-result search should NOT pollute popular searches
        await trendClient.LogSearchQueryAsync(new LogSearchQueryGrpcRequest
        {
            CityId = cityId,
            Query = "nonexistent_topic_xyz",
            ResultsCount = 0
        });

        // Verify live Redis buffer immediately serves GetPopularSearchQueries before flush
        var livePopular = await trendClient.GetPopularSearchQueriesAsync(new GetPopularSearchQueriesGrpcRequest
        {
            CityId = cityId,
            Limit = 10
        });
        Assert.Equal(2, livePopular.Items.Count);
        Assert.Equal("padel", livePopular.Items[0].Query);
        Assert.Equal(4, livePopular.Items[0].SearchCount);
        Assert.Equal("espresso", livePopular.Items[1].Query);
        Assert.Equal(1, livePopular.Items[1].SearchCount);

        // 3. Trigger Trend Recalculation (ModeratorOrAbovePolicy)
        var refreshResp = await trendClient.RefreshCityTrendsAsync(
            new RefreshCityTrendsGrpcRequest { CityId = cityId },
            headers: AuthHeaders(moderatorToken));
        Assert.True(refreshResp.GeneratedCount > 0);

        // Verify SearchQueryLog now contains persisted rows from flush
        var cityGuid = Guid.Parse(cityId);
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var persistedLogs = await db.SearchQueryLogs
                .AsNoTracking()
                .Where(l => l.CityId == cityGuid)
                .ToListAsync();

            Assert.Equal(2, persistedLogs.Count);
            Assert.Contains(persistedLogs, l => l.NormalizedQuery == "padel" && l.ResultsCount == 4);
        }

        // Verify GetPopularSearchQueries still returns exact counts after buffer flush
        var postFlushPopular = await trendClient.GetPopularSearchQueriesAsync(new GetPopularSearchQueriesGrpcRequest
        {
            CityId = cityId,
            Limit = 10
        });
        Assert.Equal("padel", postFlushPopular.Items[0].Query);
        Assert.Equal(4, postFlushPopular.Items[0].SearchCount);

        // 4. Verify GetCityTrends returns ranked items & supports TrendType filtering
        var allTrends = await trendClient.GetCityTrendsAsync(new GetCityTrendsGrpcRequest
        {
            CityId = cityId,
            Limit = 15
        });
        Assert.NotEmpty(allTrends.Items);
        Assert.Equal(1, allTrends.Items[0].Rank);

        var tagTrends = await trendClient.GetCityTrendsAsync(new GetCityTrendsGrpcRequest
        {
            CityId = cityId,
            Type = (int)TrendType.TagOrTopic,
            Limit = 10
        });
        Assert.NotEmpty(tagTrends.Items);
        Assert.All(tagTrends.Items, t => Assert.Equal((int)TrendType.TagOrTopic, t.Type));
        Assert.Equal("padel", tagTrends.Items[0].Keyword);

        var subCategoryTrends = await trendClient.GetCityTrendsAsync(new GetCityTrendsGrpcRequest
        {
            CityId = cityId,
            Type = (int)TrendType.SubCategory,
            Limit = 10
        });
        Assert.Contains(subCategoryTrends.Items, t => t.Keyword == "Coffee" && t.ActiveEkipsCount == 2);
    }
}
