using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Location;

public static class LocationErrors
{
    public static readonly Error InvalidLatitude = Error.Validation(
        "LOCATION.INVALID_LATITUDE",
        "Latitude must be a finite number between -90 and +90 degrees.");

    public static readonly Error InvalidLongitude = Error.Validation(
        "LOCATION.INVALID_LONGITUDE",
        "Longitude must be a finite number between -180 and +180 degrees.");

    public static readonly Error InvalidCountryId = Error.Validation(
        "LOCATION.INVALID_COUNTRY_ID",
        "CountryId is required and cannot be empty.");

    public static readonly Error InvalidProvinceId = Error.Validation(
        "LOCATION.INVALID_PROVINCE_ID",
        "ProvinceId is required and cannot be empty.");

    public static readonly Error InvalidCityId = Error.Validation(
        "LOCATION.INVALID_CITY_ID",
        "CityId is required and cannot be empty.");

    public static readonly Error InvalidNativeName = Error.Validation(
        "LOCATION.INVALID_NATIVE_NAME",
        "Native name is required and cannot exceed 100 characters.");

    public static readonly Error InvalidEnglishName = Error.Validation(
        "LOCATION.INVALID_ENGLISH_NAME",
        "English name is required and cannot exceed 100 characters.");

    public static readonly Error InvalidIsoCode = Error.Validation(
        "LOCATION.INVALID_ISO_CODE",
        "ISO code must be a valid 2-letter ISO 3166-1 code.");

    public static readonly Error InvalidPhonePrefix = Error.Validation(
        "LOCATION.INVALID_PHONE_PREFIX",
        "Phone prefix must start with '+' followed by 1 to 9 digits.");

    public static readonly Error InvalidCurrencyCode = Error.Validation(
        "LOCATION.INVALID_CURRENCY_CODE",
        "Currency code must be a valid 3-letter ISO 4217 code.");

    public static readonly Error InvalidTimeZoneId = Error.Validation(
        "LOCATION.INVALID_TIME_ZONE_ID",
        "Default time zone ID is required and cannot exceed 100 characters.");

    public static readonly Error InvalidDisplayOrder = Error.Validation(
        "LOCATION.INVALID_DISPLAY_ORDER",
        "Display order must be zero or a positive integer.");

    public static readonly Error InvalidZoomLevel = Error.Validation(
        "LOCATION.INVALID_ZOOM_LEVEL",
        "Default zoom level must be a finite number between 1.0 and 22.0.");

    public static readonly Error InvalidSearchQuery = Error.Validation(
        "LOCATION.INVALID_SEARCH_QUERY",
        "Search query cannot exceed 100 characters.");

    public static readonly Error InvalidMaxDistance = Error.Validation(
        "LOCATION.INVALID_MAX_DISTANCE",
        "Max distance must be between 1 and 500 kilometers.");

    public static readonly Error InvalidPageSize = Error.Validation(
        "LOCATION.INVALID_PAGE_SIZE",
        "Page size must be between 1 and 50.");

    public static readonly Error InvalidCursor = Error.Validation(
        "LOCATION.INVALID_CURSOR",
        "The provided pagination cursor is invalid.");

    public static readonly Error CountryNotFound = Error.NotFound(
        "LOCATION.COUNTRY_NOT_FOUND",
        "The specified country was not found.");

    public static readonly Error ProvinceNotFound = Error.NotFound(
        "LOCATION.PROVINCE_NOT_FOUND",
        "The specified province was not found.");

    public static readonly Error CityNotFound = Error.NotFound(
        "LOCATION.CITY_NOT_FOUND",
        "The specified city was not found.");

    public static readonly Error NoNearbyActiveCity = Error.NotFound(
        "LOCATION.NO_NEARBY_ACTIVE_CITY",
        "No active city was found within the specified distance.");

    public static readonly Error ProvinceCountryMismatch = Error.Validation(
        "LOCATION.PROVINCE_COUNTRY_MISMATCH",
        "The specified province does not belong to the specified country.");

    public static readonly Error CountryIsoCodeAlreadyExists = Error.Conflict(
        "LOCATION.COUNTRY_ISO_CODE_ALREADY_EXISTS",
        "A country with this ISO code already exists.");

    public static readonly Error CountryNameAlreadyExists = Error.Conflict(
        "LOCATION.COUNTRY_NAME_ALREADY_EXISTS",
        "A country with this name already exists.");

    public static readonly Error ProvinceAlreadyExists = Error.Conflict(
        "LOCATION.PROVINCE_ALREADY_EXISTS",
        "A province with this name already exists in the specified country.");

    public static readonly Error CityAlreadyExists = Error.Conflict(
        "LOCATION.CITY_ALREADY_EXISTS",
        "A city with this name already exists in the specified province.");
}