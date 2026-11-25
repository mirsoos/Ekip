using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Trend;

public static class TrendErrors
{
    public static readonly Error InvalidCityId = Error.Validation(
        "TREND.INVALID_CITY_ID",
        "CityId is required and cannot be empty.");

    public static readonly Error InvalidTrendType = Error.Validation(
        "TREND.INVALID_TREND_TYPE",
        "The specified trend type is invalid.");

    public static readonly Error InvalidKeyword = Error.Validation(
        "TREND.INVALID_KEYWORD",
        "Trend keyword is required and cannot exceed 150 characters.");

    public static readonly Error InvalidTrendScore = Error.Validation(
        "TREND.INVALID_TREND_SCORE",
        "Trend score cannot be negative.");

    public static readonly Error InvalidActiveEkipsCount = Error.Validation(
        "TREND.INVALID_ACTIVE_EKIPS_COUNT",
        "Active ekips count cannot be negative.");

    public static readonly Error InvalidRank = Error.Validation(
        "TREND.INVALID_RANK",
        "Trend rank must be greater than zero.");

    public static readonly Error InvalidSearchQuery = Error.Validation(
        "TREND.INVALID_SEARCH_QUERY",
        "Search query must be between 2 and 200 characters.");

    public static readonly Error InvalidResultsCount = Error.Validation(
        "TREND.INVALID_RESULTS_COUNT",
        "Search results count cannot be negative.");

    public static readonly Error InvalidLimit = Error.Validation(
        "TREND.INVALID_LIMIT",
        "Limit must be between 1 and 50.");

    public static readonly Error CityNotFound = Error.NotFound(
        "TREND.CITY_NOT_FOUND",
        "The specified city does not exist or is inactive.");
}