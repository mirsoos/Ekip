using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Configuration;

public static class ConfigurationErrors
{
    public static readonly Error InvalidKey = Error.Validation(
        "CONFIG.INVALID_KEY",
        "Setting key must be between 3 and 150 characters and contain only lowercase letters, digits, '.', '_' or '-'.");

    public static readonly Error InvalidValueJson = Error.Validation(
        "CONFIG.INVALID_VALUE_JSON",
        "Setting value must be a valid non-empty JSON payload.");

    public static readonly Error InvalidDescription = Error.Validation(
        "CONFIG.INVALID_DESCRIPTION",
        "Description is required and cannot exceed 500 characters.");

    public static readonly Error InvalidPageSize = Error.Validation(
        "CONFIG.INVALID_PAGE_SIZE",
        "Page size must be between 1 and 50.");

    public static readonly Error InvalidCursor = Error.Validation(
        "CONFIG.INVALID_CURSOR",
        "The provided pagination cursor is invalid.");

    public static readonly Error SettingNotFound = Error.NotFound(
        "CONFIG.SETTING_NOT_FOUND",
        "The requested system setting was not found.");

    public static readonly Error SettingUpdateInProgress = Error.Conflict(
        "CONFIG.SETTING_UPDATE_IN_PROGRESS",
        "Another update to this setting is already in progress.");
}