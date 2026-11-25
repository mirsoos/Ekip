using System.Text.Json;
using Ekip.Domain.Base;
using Ekip.Domain.Errors.Configuration;
using Ekip.Domain.Events.Configuration;
using Ekip.Domain.Extensions;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Configuration;

public class SystemSetting : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public string Key { get; private set; } = null!;
    public string ValueJson { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public bool IsPublic { get; private set; }
    public Guid CreatedByAdminId { get; private set; }
    public Guid? UpdatedByAdminId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private SystemSetting() { }

    private SystemSetting(
        string key,
        string valueJson,
        string description,
        bool isPublic,
        Guid createdByAdminId,
        DateTime createdAtUtc)
    {
        Key = key;
        ValueJson = valueJson;
        Description = description;
        IsPublic = isPublic;
        CreatedByAdminId = createdByAdminId;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<SystemSetting> Create(
        string key,
        string valueJson,
        string description,
        bool isPublic,
        Guid adminId,
        DateTime utcNow)
    {
        if (adminId == Guid.Empty)
            throw new ArgumentException("AdminId cannot be empty.", nameof(adminId));

        if (!key.TryNormalizeSettingKey(out var normalizedKey))
            return ConfigurationErrors.InvalidKey;

        if (!TryNormalizeJson(valueJson, out var normalizedJson))
            return ConfigurationErrors.InvalidValueJson;

        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > 500)
            return ConfigurationErrors.InvalidDescription;

        var setting = new SystemSetting(
            normalizedKey,
            normalizedJson,
            description.Trim(),
            isPublic,
            adminId,
            utcNow);

        setting.AddDomainEvent(new SystemSettingChangedDomainEvent(
            setting.Id,
            setting.Key,
            setting.IsPublic,
            adminId,
            utcNow));

        return setting;
    }

    public Result Update(
        string valueJson,
        string description,
        bool isPublic,
        Guid adminId,
        DateTime utcNow)
    {
        if (adminId == Guid.Empty)
            throw new ArgumentException("AdminId cannot be empty.", nameof(adminId));

        if (!TryNormalizeJson(valueJson, out var normalizedJson))
            return ConfigurationErrors.InvalidValueJson;

        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > 500)
            return ConfigurationErrors.InvalidDescription;

        ValueJson = normalizedJson;
        Description = description.Trim();
        IsPublic = isPublic;
        UpdatedByAdminId = adminId;

        AddDomainEvent(new SystemSettingChangedDomainEvent(
            Id,
            Key,
            IsPublic,
            adminId,
            utcNow));

        return Result.Success();
    }

    private static bool TryNormalizeJson(string? rawJson, out string normalizedJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            normalizedJson = string.Empty;
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            normalizedJson = JsonSerializer.Serialize(doc.RootElement);
            return true;
        }
        catch (JsonException)
        {
            normalizedJson = string.Empty;
            return false;
        }
    }
}