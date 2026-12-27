using Ekip.Api.Grpc.Admin;
using Ekip.Api.Grpc.Location;
using Ekip.Domain.Enums.Admin;
using Ekip.IntegrationTests.Infrastructure;
using Grpc.Core;
using Xunit;

namespace Ekip.IntegrationTests.Features.Location;

[Collection("IntegrationTests")]
public sealed class LocationTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task ThreeTierHierarchy_RedisCacheInvalidation_And_CascadingDeactivation_ShouldWorkEndToEnd()
    {
        using var channel = CreateGrpcChannel();
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var client = new LocationGrpc.LocationGrpcClient(channel);

        var (_, commercialToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.CommercialAgent);

        // 1. Create Country (Turkey - unique ISO for this test)
        var countryResp = await client.CreateCountryAsync(new CreateCountryGrpcRequest
        {
            NativeName = "Türkiye",
            EnglishName = "Turkey",
            IsoCode = "tr",
            PhonePrefix = "+90",
            CurrencyCode = "try",
            DefaultTimeZoneId = "Europe/Istanbul",
            DisplayOrder = 2,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));
        var countryId = countryResp.CountryId;

        // Verify ISO lookup (warms Redis cache)
        var byIso = await client.GetCountryByIsoCodeAsync(new GetCountryByIsoCodeGrpcRequest { IsoCode = "TR" });
        Assert.Equal(countryId, byIso.Id);
        Assert.Equal("TRY", byIso.CurrencyCode);
        Assert.Equal("+90", byIso.PhonePrefix);

        // Verify active countries list (warms Redis cache)
        var activeCountries = await client.GetActiveCountriesAsync(new GetActiveCountriesGrpcRequest());
        Assert.Contains(activeCountries.Items, c => c.Id == countryId && c.IsoCode == "TR");

        // 2. Create Provinces & Cities
        var istanbulProv = await client.CreateProvinceAsync(new CreateProvinceGrpcRequest
        {
            CountryId = countryId,
            NativeName = "İstanbul",
            EnglishName = "Istanbul Province",
            DisplayOrder = 1,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        var antalyaProv = await client.CreateProvinceAsync(new CreateProvinceGrpcRequest
        {
            CountryId = countryId,
            NativeName = "Antalya",
            EnglishName = "Antalya Province",
            DisplayOrder = 2,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        await client.UpdateProvinceAsync(new UpdateProvinceGrpcRequest
        {
            ProvinceId = antalyaProv.ProvinceId,
            Patch = new ProvincePatch { DisplayOrder = 3 },
            UpdateMask = new Google.Protobuf.WellKnownTypes.FieldMask { Paths = { "display_order" } }
        }, AuthHeaders(commercialToken), cancellationToken: TestContext.Current.CancellationToken);

        var provinces = await client.GetProvincesByCountryAsync(new GetProvincesByCountryGrpcRequest
        {
            CountryId = countryId
        });
        Assert.Equal(2, provinces.Items.Count);
        Assert.Equal(istanbulProv.ProvinceId, provinces.Items[0].Id);
        Assert.Equal(antalyaProv.ProvinceId, provinces.Items[1].Id);

        var kadikoy = await client.CreateCityAsync(new CreateCityGrpcRequest
        {
            CountryId = countryId,
            ProvinceId = istanbulProv.ProvinceId,
            NativeName = "Kadıköy",
            EnglishName = "Kadikoy",
            Latitude = 40.9819,
            Longitude = 29.0254,
            DefaultZoomLevel = 13.0,
            DisplayOrder = 1,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        var besiktas = await client.CreateCityAsync(new CreateCityGrpcRequest
        {
            CountryId = countryId,
            ProvinceId = istanbulProv.ProvinceId,
            NativeName = "Beşiktaş",
            EnglishName = "Besiktas",
            Latitude = 41.0422,
            Longitude = 29.0083,
            DefaultZoomLevel = 13.5,
            DisplayOrder = 2,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        // Warm cities cache
        var citiesBefore = await client.GetCitiesByProvinceAsync(new GetCitiesByProvinceGrpcRequest
        {
            ProvinceId = istanbulProv.ProvinceId
        });
        Assert.Equal(2, citiesBefore.Items.Count);
        Assert.Equal(kadikoy.CityId, citiesBefore.Items[0].Id);
        Assert.Equal(besiktas.CityId, citiesBefore.Items[1].Id);

        // 3. Update City -> verify cache invalidated immediately
        await client.UpdateCityAsync(new UpdateCityGrpcRequest
        {
            CityId = besiktas.CityId,
            Patch = new CityPatch { NativeName = "Beşiktaş Merkez",
            EnglishName = "Besiktas Center",
            Latitude = 41.0430,
            Longitude = 29.0090,
            DefaultZoomLevel = 14.0,
            DisplayOrder = 0,
            IsActive = true },
            UpdateMask = new Google.Protobuf.WellKnownTypes.FieldMask { Paths = { "native_name", "english_name", "latitude", "longitude", "default_zoom_level", "display_order", "is_active" } }
        }, headers: AuthHeaders(commercialToken));

        var citiesAfterUpdate = await client.GetCitiesByProvinceAsync(new GetCitiesByProvinceGrpcRequest
        {
            ProvinceId = istanbulProv.ProvinceId
        });
        Assert.Equal(2, citiesAfterUpdate.Items.Count);
        Assert.Equal(besiktas.CityId, citiesAfterUpdate.Items[0].Id);
        Assert.Equal("Besiktas Center", citiesAfterUpdate.Items[0].EnglishName);

        // 4. Deactivate Country -> cascading invalidation hides provinces, cities & ISO lookup
        await client.UpdateCountryAsync(new UpdateCountryGrpcRequest
        {
            CountryId = countryId,
            Patch = new CountryPatch { NativeName = "Türkiye",
            EnglishName = "Turkey",
            IsoCode = "TR",
            PhonePrefix = "+90",
            CurrencyCode = "TRY",
            DefaultTimeZoneId = "Europe/Istanbul",
            DisplayOrder = 2,
            IsActive = false },
            UpdateMask = new Google.Protobuf.WellKnownTypes.FieldMask { Paths = { "native_name", "english_name", "iso_code", "phone_prefix", "currency_code", "default_time_zone_id", "display_order", "is_active" } }
        }, headers: AuthHeaders(commercialToken));

        var activeAfterDeactivate = await client.GetActiveCountriesAsync(new GetActiveCountriesGrpcRequest());
        Assert.DoesNotContain(activeAfterDeactivate.Items, c => c.Id == countryId);

        var isoNotFoundEx = await Assert.ThrowsAsync<RpcException>(async () =>
            await client.GetCountryByIsoCodeAsync(new GetCountryByIsoCodeGrpcRequest { IsoCode = "TR" }));
        AssertRpcError(isoNotFoundEx, StatusCode.NotFound, "LOCATION.COUNTRY_NOT_FOUND");

        var provincesWhenCountryInactive = await client.GetProvincesByCountryAsync(
            new GetProvincesByCountryGrpcRequest { CountryId = countryId });
        Assert.Empty(provincesWhenCountryInactive.Items);

        var citiesWhenCountryInactive = await client.GetCitiesByProvinceAsync(
            new GetCitiesByProvinceGrpcRequest { ProvinceId = istanbulProv.ProvinceId });
        Assert.Empty(citiesWhenCountryInactive.Items);
    }

    [Fact]
    public async Task SearchCities_PgTrgmAndKeysetPagination_And_FindNearestCity_PostGisGist_ShouldWork()
    {
        using var channel = CreateGrpcChannel();
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var client = new LocationGrpc.LocationGrpcClient(channel);

        var (_, commercialToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.CommercialAgent);

        var uaeResp = await client.CreateCountryAsync(new CreateCountryGrpcRequest
        {
            NativeName = "الإمارات",
            EnglishName = "United Arab Emirates",
            IsoCode = "AE",
            PhonePrefix = "+971",
            CurrencyCode = "AED",
            DefaultTimeZoneId = "Asia/Dubai",
            DisplayOrder = 3,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));
        var countryId = uaeResp.CountryId;

        var dubaiProv = await client.CreateProvinceAsync(new CreateProvinceGrpcRequest
        {
            CountryId = countryId,
            NativeName = "دبي",
            EnglishName = "Dubai Emirate",
            DisplayOrder = 1,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        var abuDhabiProv = await client.CreateProvinceAsync(new CreateProvinceGrpcRequest
        {
            CountryId = countryId,
            NativeName = "أبوظبي",
            EnglishName = "Abu Dhabi Emirate",
            DisplayOrder = 2,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        var dubaiCity = await client.CreateCityAsync(new CreateCityGrpcRequest
        {
            CountryId = countryId,
            ProvinceId = dubaiProv.ProvinceId,
            NativeName = "دبي مارينا",
            EnglishName = "Dubai Marina",
            Latitude = 25.0805,
            Longitude = 55.1403,
            DefaultZoomLevel = 13.0,
            DisplayOrder = 1,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        var dubaiDowntown = await client.CreateCityAsync(new CreateCityGrpcRequest
        {
            CountryId = countryId,
            ProvinceId = dubaiProv.ProvinceId,
            NativeName = "وسط دبي",
            EnglishName = "Downtown Dubai",
            Latitude = 25.1972,
            Longitude = 55.2744,
            DefaultZoomLevel = 13.0,
            DisplayOrder = 2,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        var abuDhabiCity = await client.CreateCityAsync(new CreateCityGrpcRequest
        {
            CountryId = countryId,
            ProvinceId = abuDhabiProv.ProvinceId,
            NativeName = "مدينة أبوظبي",
            EnglishName = "Abu Dhabi City",
            Latitude = 24.4539,
            Longitude = 54.3773,
            DefaultZoomLevel = 12.0,
            DisplayOrder = 3,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        // 1. Substring search via pg_trgm GIN index + Keyset Pagination (PageSize = 1)
        var page1 = await client.SearchCitiesAsync(new SearchCitiesGrpcRequest
        {
            CountryId = countryId,
            SearchTerm = "dubai",
            PageSize = 1
        });

        Assert.Single(page1.Items);
        Assert.Equal(dubaiCity.CityId, page1.Items[0].Id);
        Assert.Equal("Dubai Emirate", page1.Items[0].ProvinceEnglishName);
        Assert.True(page1.HasMore);
        Assert.True(page1.HasNextCursor);

        var page2 = await client.SearchCitiesAsync(new SearchCitiesGrpcRequest
        {
            CountryId = countryId,
            SearchTerm = "dubai",
            Cursor = page1.NextCursor,
            PageSize = 1
        });

        Assert.Single(page2.Items);
        Assert.Equal(dubaiDowntown.CityId, page2.Items[0].Id);
        Assert.False(page2.HasMore);

        // Native Arabic substring search
        var nativeSearch = await client.SearchCitiesAsync(new SearchCitiesGrpcRequest
        {
            CountryId = countryId,
            SearchTerm = "أبوظبي",
            PageSize = 10
        });
        var matchedAbuDhabi = Assert.Single(nativeSearch.Items);
        Assert.Equal(abuDhabiCity.CityId, matchedAbuDhabi.Id);

        // 2. PostGIS GIST Nearest City lookup (coordinates ~2 km from Burj Khalifa / Downtown Dubai)
        var nearest = await client.FindNearestCityAsync(new FindNearestCityGrpcRequest
        {
            Latitude = 25.2048,
            Longitude = 55.2708,
            MaxDistanceKm = 50.0
        });

        Assert.Equal("AE", nearest.Country.IsoCode);
        Assert.Equal(dubaiProv.ProvinceId, nearest.Province.Id);
        Assert.Equal(dubaiDowntown.CityId, nearest.City.Id);
        Assert.InRange(nearest.DistanceMeters, 100.0, 2000.0);

        // 3. Coordinates far away (middle of Atlantic Ocean) -> LOCATION.NO_NEARBY_ACTIVE_CITY
        var farAwayEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await client.FindNearestCityAsync(new FindNearestCityGrpcRequest
            {
                Latitude = 0.0,
                Longitude = -30.0,
                MaxDistanceKm = 100.0
            });
        });
        AssertRpcError(farAwayEx, StatusCode.NotFound, "LOCATION.NO_NEARBY_ACTIVE_CITY");
    }

    [Fact]
    public async Task Location_Conflicts_CrossCountryMismatch_Authorization_And_ValidationErrors_ShouldFailProperly()
    {
        using var channel = CreateGrpcChannel();
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var client = new LocationGrpc.LocationGrpcClient(channel);

        var (_, moderatorToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.Moderator);
        var (_, commercialToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.CommercialAgent);

        // Moderator cannot create countries (CommercialOrAbovePolicy)
        var forbiddenEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await client.CreateCountryAsync(new CreateCountryGrpcRequest
            {
                NativeName = "Unauthorized",
                EnglishName = "Unauthorized",
                IsoCode = "XX",
                PhonePrefix = "+99",
                CurrencyCode = "XXX",
                DefaultTimeZoneId = "UTC",
                IsActive = true
            }, headers: AuthHeaders(moderatorToken));
        });
        Assert.Equal(StatusCode.PermissionDenied, forbiddenEx.StatusCode);

        var deResp = await client.CreateCountryAsync(new CreateCountryGrpcRequest
        {
            NativeName = "Deutschland",
            EnglishName = "Germany",
            IsoCode = "DE",
            PhonePrefix = "+49",
            CurrencyCode = "EUR",
            DefaultTimeZoneId = "Europe/Berlin",
            DisplayOrder = 10,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        var frResp = await client.CreateCountryAsync(new CreateCountryGrpcRequest
        {
            NativeName = "France",
            EnglishName = "France",
            IsoCode = "FR",
            PhonePrefix = "+33",
            CurrencyCode = "EUR",
            DefaultTimeZoneId = "Europe/Paris",
            DisplayOrder = 11,
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        // Duplicate ISO code
        var dupIsoEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await client.CreateCountryAsync(new CreateCountryGrpcRequest
            {
                NativeName = "Deutschland 2",
                EnglishName = "Germany 2",
                IsoCode = "de",
                PhonePrefix = "+49",
                CurrencyCode = "EUR",
                DefaultTimeZoneId = "Europe/Berlin",
                IsActive = true
            }, headers: AuthHeaders(commercialToken));
        });
        AssertRpcError(dupIsoEx, StatusCode.FailedPrecondition, "LOCATION.COUNTRY_ISO_CODE_ALREADY_EXISTS");

        // Cross-country province mismatch on CreateCity
        var bavaria = await client.CreateProvinceAsync(new CreateProvinceGrpcRequest
        {
            CountryId = deResp.CountryId,
            NativeName = "Bayern",
            EnglishName = "Bavaria",
            IsActive = true
        }, headers: AuthHeaders(commercialToken));

        var mismatchEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await client.CreateCityAsync(new CreateCityGrpcRequest
            {
                CountryId = frResp.CountryId,
                ProvinceId = bavaria.ProvinceId,
                NativeName = "München",
                EnglishName = "Munich",
                Latitude = 48.1351,
                Longitude = 11.5820,
                IsActive = true
            }, headers: AuthHeaders(commercialToken));
        });
        AssertRpcError(mismatchEx, StatusCode.InvalidArgument, "LOCATION.PROVINCE_COUNTRY_MISMATCH");

        // Invalid coordinates
        var invalidLatEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await client.FindNearestCityAsync(new FindNearestCityGrpcRequest
            {
                Latitude = 95.0,
                Longitude = 10.0
            });
        });
        AssertRpcError(invalidLatEx, StatusCode.InvalidArgument, "LOCATION.INVALID_LATITUDE");
    }
}