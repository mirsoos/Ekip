using Ekip.Domain.Base;
using Ekip.Domain.Errors.Trend;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Trend;

public class SearchQueryLog : BaseEntity, IAggregateRoot, ICreatedAuditable
{
    public Guid? UserId { get; private set; }
    public Guid CityId { get; private set; }
    public string NormalizedQuery { get; private set; } = null!;
    public int ResultsCount { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private SearchQueryLog() { }

    private SearchQueryLog(
        Guid? userId,
        Guid cityId,
        string normalizedQuery,
        int resultsCount,
        DateTime createdAtUtc)
    {
        UserId = userId;
        CityId = cityId;
        NormalizedQuery = normalizedQuery;
        ResultsCount = resultsCount;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<SearchQueryLog> Create(
        Guid cityId,
        string query,
        int resultsCount,
        DateTime utcNow,
        Guid? userId = null)
    {
        if (cityId == Guid.Empty)
            throw new ArgumentException("CityId cannot be empty.", nameof(cityId));

        if (userId.HasValue && userId.Value == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty when provided.", nameof(userId));

        if (string.IsNullOrWhiteSpace(query))
            return TrendErrors.InvalidSearchQuery;

        var normalized = string.Join(' ', query.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (normalized.Length is < 2 or > 200)
            return TrendErrors.InvalidSearchQuery;

        if (resultsCount < 0)
            return TrendErrors.InvalidResultsCount;

        return new SearchQueryLog(
            userId,
            cityId,
            normalized,
            resultsCount,
            utcNow);
    }
}