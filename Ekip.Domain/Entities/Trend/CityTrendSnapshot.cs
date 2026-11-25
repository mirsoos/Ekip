using Ekip.Domain.Base;
using Ekip.Domain.Enums.Trend;
using Ekip.Domain.Errors.Trend;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Trend;

public class CityTrendSnapshot : BaseEntity, IAggregateRoot, ICreatedAuditable
{
    public Guid CityId { get; private set; }
    public TrendType Type { get; private set; }
    public string Keyword { get; private set; } = null!;
    public decimal TrendScore { get; private set; }
    public int ActiveEkipsCount { get; private set; }
    public int Rank { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private CityTrendSnapshot() { }

    private CityTrendSnapshot(
        Guid cityId,
        TrendType type,
        string keyword,
        decimal trendScore,
        int activeEkipsCount,
        int rank,
        DateTime createdAtUtc)
    {
        CityId = cityId;
        Type = type;
        Keyword = keyword;
        TrendScore = trendScore;
        ActiveEkipsCount = activeEkipsCount;
        Rank = rank;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<CityTrendSnapshot> Create(
        Guid cityId,
        TrendType type,
        string keyword,
        decimal trendScore,
        int activeEkipsCount,
        int rank,
        DateTime utcNow)
    {
        if (cityId == Guid.Empty)
            throw new ArgumentException("CityId cannot be empty.", nameof(cityId));

        if (!Enum.IsDefined(type))
            return TrendErrors.InvalidTrendType;

        if (string.IsNullOrWhiteSpace(keyword) || keyword.Trim().Length > 150)
            return TrendErrors.InvalidKeyword;

        var roundedScore = Math.Round(trendScore, 4);
        if (roundedScore < 0m)
            return TrendErrors.InvalidTrendScore;

        if (activeEkipsCount < 0)
            return TrendErrors.InvalidActiveEkipsCount;

        if (rank < 1)
            return TrendErrors.InvalidRank;

        return new CityTrendSnapshot(
            cityId,
            type,
            keyword.Trim(),
            roundedScore,
            activeEkipsCount,
            rank,
            utcNow);
    }
}