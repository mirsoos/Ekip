using Ekip.Domain.Entities.Configuration;
using Ekip.Domain.Errors.Configuration;
using Ekip.Domain.Events.Configuration;
using Ekip.Domain.UnitTests.Helpers;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class SystemSettingTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void SystemSetting_Create_And_Update_Should_Normalize_Key_Validate_Json_And_Emit_Events()
    {
        var adminId = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() =>
            SystemSetting.Create("app.version", "{\"min\":\"1.0.0\"}", "Desc", true, Guid.Empty, UtcNow));

        ResultAssert.Failure(
            SystemSetting.Create("ab", "{\"v\":1}", "Desc", true, adminId, UtcNow),
            ConfigurationErrors.InvalidKey);

        ResultAssert.Failure(
            SystemSetting.Create(".bad.key", "{\"v\":1}", "Desc", true, adminId, UtcNow),
            ConfigurationErrors.InvalidKey);

        ResultAssert.Failure(
            SystemSetting.Create("app.bad key", "{\"v\":1}", "Desc", true, adminId, UtcNow),
            ConfigurationErrors.InvalidKey);

        ResultAssert.Failure(
            SystemSetting.Create("app.force_update", "{not-valid-json", "Desc", true, adminId, UtcNow),
            ConfigurationErrors.InvalidValueJson);

        ResultAssert.Failure(
            SystemSetting.Create("app.force_update", "{\"v\":1}", "   ", true, adminId, UtcNow),
            ConfigurationErrors.InvalidDescription);

        var setting = ResultAssert.Success(SystemSetting.Create(
            "  App.Force_Update_Version  ",
            " { \"minVersion\" : \"2.0.0\", \"force\" : true } ",
            "  Minimum supported mobile app version  ",
            isPublic: true,
            adminId: adminId,
            utcNow: UtcNow));

        Assert.Equal("app.force_update_version", setting.Key);
        Assert.Equal("{\"minVersion\":\"2.0.0\",\"force\":true}", setting.ValueJson);
        Assert.Equal("Minimum supported mobile app version", setting.Description);
        Assert.True(setting.IsPublic);
        Assert.Equal(adminId, setting.CreatedByAdminId);
        Assert.Null(setting.UpdatedByAdminId);

        var createdEv = ResultAssert.HasDomainEvent<SystemSettingChangedDomainEvent>(setting);
        Assert.Equal(setting.Id, createdEv.SettingId);
        Assert.Equal("app.force_update_version", createdEv.Key);

        var secondAdminId = Guid.CreateVersion7();
        ResultAssert.Failure(
            setting.Update("invalid", "Updated", false, secondAdminId, UtcNow.AddMinutes(5)),
            ConfigurationErrors.InvalidValueJson);

        ResultAssert.Success(setting.Update(
            "{\"minVersion\":\"2.1.0\",\"force\":false}",
            "Updated description",
            isPublic: false,
            adminId: secondAdminId,
            utcNow: UtcNow.AddMinutes(5)));

        Assert.Equal("{\"minVersion\":\"2.1.0\",\"force\":false}", setting.ValueJson);
        Assert.Equal("Updated description", setting.Description);
        Assert.False(setting.IsPublic);
        Assert.Equal(secondAdminId, setting.UpdatedByAdminId);
    }
}