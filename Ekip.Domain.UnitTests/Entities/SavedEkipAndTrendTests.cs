using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Entities.Trend;
using Ekip.Domain.Enums.Trend;
using Ekip.Domain.Errors.Trend;
using Ekip.Domain.UnitTests.Helpers;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class SavedEkipAndTrendTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void SavedEkip_Create_Should_Enforce_Guards()
    {
        Assert.Throws<ArgumentException>(() => SavedEkip.Create(Guid.Empty, Guid.CreateVersion7(), UtcNow));
        Assert.Throws<ArgumentException>(() => SavedEkip.Create(Guid.CreateVersion7(), Guid.Empty, UtcNow));

        var userId = Guid.CreateVersion7();
        var ekipId = Guid.CreateVersion7();
        var saved = SavedEkip.Create(userId, ekipId, UtcNow);

        Assert.Equal(userId, saved.UserId);
        Assert.Equal(ekipId, saved.EkipId);
        Assert.Equal(UtcNow, saved.CreatedAtUtc);
    }

    [Fact]
    public void CityTrendSnapshot_And_SearchQueryLog_Should_Normalize_And_Validate_Boundaries()
    {
        var cityId = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() =>
            CityTrendSnapshot.Create(Guid.Empty, TrendType.TagOrTopic, "coffee", 10m, 3, 1, UtcNow));

        ResultAssert.Failure(
            CityTrendSnapshot.Create(cityId, (TrendType)99, "coffee", 10m, 3, 1, UtcNow),
            TrendErrors.InvalidTrendType);

        ResultAssert.Failure(
            CityTrendSnapshot.Create(cityId, TrendType.TagOrTopic, "   ", 10m, 3, 1, UtcNow),
            TrendErrors.InvalidKeyword);

        ResultAssert.Failure(
            CityTrendSnapshot.Create(cityId, TrendType.TagOrTopic, "coffee", -1m, 3, 1, UtcNow),
            TrendErrors.InvalidTrendScore);

        ResultAssert.Failure(
            CityTrendSnapshot.Create(cityId, TrendType.TagOrTopic, "coffee", 10m, -1, 1, UtcNow),
            TrendErrors.InvalidActiveEkipsCount);

        ResultAssert.Failure(
            CityTrendSnapshot.Create(cityId, TrendType.TagOrTopic, "coffee", 10m, 3, 0, UtcNow),
            TrendErrors.InvalidRank);

        var snapshot = ResultAssert.Success(
            CityTrendSnapshot.Create(cityId, TrendType.SubCategory, "  Boardgames  ", 12.34567m, 4, 1, UtcNow));

        Assert.Equal("Boardgames", snapshot.Keyword);
        Assert.Equal(12.3457m, snapshot.TrendScore);
        Assert.Equal(1, snapshot.Rank);

        // SearchQueryLog normalization & boundaries
        Assert.Throws<ArgumentException>(() =>
            SearchQueryLog.Create(Guid.Empty, "coffee", 1, UtcNow));

        ResultAssert.Failure(
            SearchQueryLog.Create(cityId, "a", 1, UtcNow),
            TrendErrors.InvalidSearchQuery);

        ResultAssert.Failure(
            SearchQueryLog.Create(cityId, "coffee", -1, UtcNow),
            TrendErrors.InvalidResultsCount);

        var log = ResultAssert.Success(
            SearchQueryLog.Create(cityId, "  Specialty   COFFEE   Night  ", 5, UtcNow));

        Assert.Equal("specialty coffee night", log.NormalizedQuery);
        Assert.Equal(5, log.ResultsCount);
    }
}