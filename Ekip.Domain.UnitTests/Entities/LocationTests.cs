using Ekip.Domain.Entities.Location;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.UnitTests.Helpers;
using Ekip.Domain.ValueObjects.Ekip;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class LocationTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Country_Create_And_Update_Should_Normalize_And_Enforce_Boundaries()
    {
        ResultAssert.Failure(
            Country.Create("   ", "Iran", "IR", "+98", "IRR", "Asia/Tehran", UtcNow),
            LocationErrors.InvalidNativeName);

        ResultAssert.Failure(
            Country.Create("ایران", new string('a', 101), "IR", "+98", "IRR", "Asia/Tehran", UtcNow),
            LocationErrors.InvalidEnglishName);

        ResultAssert.Failure(
            Country.Create("ایران", "Iran", "IRN", "+98", "IRR", "Asia/Tehran", UtcNow),
            LocationErrors.InvalidIsoCode);

        ResultAssert.Failure(
            Country.Create("ایران", "Iran", "1R", "+98", "IRR", "Asia/Tehran", UtcNow),
            LocationErrors.InvalidIsoCode);

        ResultAssert.Failure(
            Country.Create("ایران", "Iran", "IR", "98", "IRR", "Asia/Tehran", UtcNow),
            LocationErrors.InvalidPhonePrefix);

        ResultAssert.Failure(
            Country.Create("ایران", "Iran", "IR", "+98", "IR", "Asia/Tehran", UtcNow),
            LocationErrors.InvalidCurrencyCode);

        ResultAssert.Failure(
            Country.Create("ایران", "Iran", "IR", "+98", "IRR", "  ", UtcNow),
            LocationErrors.InvalidTimeZoneId);

        ResultAssert.Failure(
            Country.Create("ایران", "Iran", "IR", "+98", "IRR", "Asia/Tehran", UtcNow, displayOrder: -1),
            LocationErrors.InvalidDisplayOrder);

        var country = ResultAssert.Success(
            Country.Create("  ایران  ", "  Iran  ", " ir ", " +98 ", " irr ", " Asia/Tehran ", UtcNow, displayOrder: 1));

        Assert.Equal("ایران", country.NativeName);
        Assert.Equal("Iran", country.EnglishName);
        Assert.Equal("IR", country.IsoCode);
        Assert.Equal("+98", country.PhonePrefix);
        Assert.Equal("IRR", country.CurrencyCode);
        Assert.Equal("Asia/Tehran", country.DefaultTimeZoneId);
        Assert.Equal(1, country.DisplayOrder);
        Assert.True(country.IsActive);

        ResultAssert.Success(country.Update("Türkiye", "Turkey", "tr", "+90", "try", "Europe/Istanbul", 2, false));
        Assert.Equal("TR", country.IsoCode);
        Assert.Equal("TRY", country.CurrencyCode);
        Assert.False(country.IsActive);

        country.SetActiveStatus(true);
        Assert.True(country.IsActive);
    }

    [Fact]
    public void Province_And_City_Create_And_Update_Should_Enforce_Guards_And_Boundaries()
    {
        var countryId = Guid.CreateVersion7();
        var center = ResultAssert.Success(GeoLocation.Create(36.6550, 51.4204));

        Assert.Throws<ArgumentException>(() =>
            Province.Create(Guid.Empty, "مازندران", "Mazandaran", UtcNow));

        ResultAssert.Failure(
            Province.Create(countryId, "", "Mazandaran", UtcNow),
            LocationErrors.InvalidNativeName);

        ResultAssert.Failure(
            Province.Create(countryId, "مازندران", "Mazandaran", UtcNow, displayOrder: -1),
            LocationErrors.InvalidDisplayOrder);

        var province = ResultAssert.Success(
            Province.Create(countryId, "  مازندران  ", "  Mazandaran  ", UtcNow, displayOrder: 3));

        Assert.Equal("مازندران", province.NativeName);
        Assert.Equal("Mazandaran", province.EnglishName);
        Assert.Equal(3, province.DisplayOrder);

        Assert.Throws<ArgumentException>(() =>
            City.Create(Guid.Empty, province.Id, "چالوس", "Chalus", center, UtcNow));
        Assert.Throws<ArgumentException>(() =>
            City.Create(countryId, Guid.Empty, "چالوس", "Chalus", center, UtcNow));
        Assert.Throws<ArgumentNullException>(() =>
            City.Create(countryId, province.Id, "چالوس", "Chalus", null!, UtcNow));

        ResultAssert.Failure(
            City.Create(countryId, province.Id, "چالوس", "Chalus", center, UtcNow, defaultZoomLevel: 0.5),
            LocationErrors.InvalidZoomLevel);

        ResultAssert.Failure(
            City.Create(countryId, province.Id, "چالوس", "Chalus", center, UtcNow, defaultZoomLevel: 22.5),
            LocationErrors.InvalidZoomLevel);

        ResultAssert.Failure(
            City.Create(countryId, province.Id, "چالوس", "Chalus", center, UtcNow, displayOrder: -1),
            LocationErrors.InvalidDisplayOrder);

        var city = ResultAssert.Success(
            City.Create(countryId, province.Id, "  چالوس  ", "  Chalus  ", center, UtcNow, defaultZoomLevel: 13.5, displayOrder: 1));

        Assert.Equal("چالوس", city.NativeName);
        Assert.Equal("Chalus", city.EnglishName);
        Assert.Equal(13.5, city.DefaultZoomLevel);

        var newCenter = ResultAssert.Success(GeoLocation.Create(36.5659, 51.5000));
        ResultAssert.Success(city.Update("نوشهر", "Nowshahr", newCenter, 12.5, 2, false));
        Assert.Equal("نوشهر", city.NativeName);
        Assert.Equal("Nowshahr", city.EnglishName);
        Assert.Equal(newCenter, city.CenterPoint);
        Assert.False(city.IsActive);
    }
}