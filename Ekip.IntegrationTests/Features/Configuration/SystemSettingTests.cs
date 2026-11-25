using System.Text.Json;
using Ekip.Api.Grpc.Admin;
using Ekip.Api.Grpc.Configuration;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.Admin;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using AdminAccountEntity = Ekip.Domain.Entities.Admin.AdminAccount;

namespace Ekip.IntegrationTests.Features.Configuration;

[Collection("IntegrationTests")]
public sealed class SystemSettingTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private const string AdminPassword = "AdminSuperSecret123!";

    private static Metadata AuthHeaders(string accessToken) =>
        new() { { "Authorization", $"Bearer {accessToken}" } };

    private async Task<string> SeedAndLoginAdminAsync(AdminGrpc.AdminGrpcClient adminClient, AdminRole role)
    {
        string userName;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

            var suffix = Guid.NewGuid().ToString("N")[..8];
            userName = $"cfg_adm_{suffix}";
            var hash = await hasher.HashAsync(AdminPassword);

            var admin = AdminAccountEntity.Create(
                userName,
                $"{userName}@ekip.app",
                "Config",
                "Admin",
                hash,
                role,
                DateTime.UtcNow).Value;

            db.AdminAccounts.Add(admin);
            await db.SaveChangesAsync();
        }

        var login = await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
        {
            UserName = userName,
            Password = AdminPassword,
            IpAddress = "10.40.0.1"
        });

        return login.AccessToken;
    }

    [Fact]
    public async Task SystemSettings_SuperAdminWrite_PublicCacheInvalidation_Visibility_And_AuditLog_ShouldWork()
    {
        using var channel = CreateGrpcChannel();
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var configClient = new ConfigurationGrpc.ConfigurationGrpcClient(channel);

        var superAdminToken = await SeedAndLoginAdminAsync(adminClient, AdminRole.SuperAdmin);
        var moderatorToken = await SeedAndLoginAdminAsync(adminClient, AdminRole.Moderator);

        // 1. Moderator CANNOT upsert settings (SuperAdminOnlyPolicy)
        var modUpsertEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await configClient.UpsertSystemSettingAsync(new UpsertSystemSettingGrpcRequest
            {
                Key = "feature.voice_chat",
                ValueJson = "{\"enabled\":true}",
                Description = "Voice chat toggle",
                IsPublic = true
            }, headers: AuthHeaders(moderatorToken));
        });
        Assert.Equal(StatusCode.PermissionDenied, modUpsertEx.StatusCode);

        // 2. SuperAdmin creates 1 public setting and 1 private setting
        var publicKey = $"app.force_update_{Guid.NewGuid():N}"[..24];
        var privateKey = $"billing.secret_timeout_{Guid.NewGuid():N}"[..28];

        var upsertPublic = await configClient.UpsertSystemSettingAsync(new UpsertSystemSettingGrpcRequest
        {
            Key = publicKey.ToUpperInvariant(),
            ValueJson = "{ \"minVersion\" : \"1.2.0\", \"force\" : false }",
            Description = "Mobile min version",
            IsPublic = true,
            IpAddress = "10.40.0.1"
        }, headers: AuthHeaders(superAdminToken));
        var publicSettingId = Guid.Parse(upsertPublic.SettingId);

        await configClient.UpsertSystemSettingAsync(new UpsertSystemSettingGrpcRequest
        {
            Key = privateKey,
            ValueJson = "{\"minutes\":10}",
            Description = "Internal gateway timeout",
            IsPublic = false,
            IpAddress = "10.40.0.1"
        }, headers: AuthHeaders(superAdminToken));

        // 3. Public endpoints warm Redis cache and NEVER expose private settings
        var publicList = await configClient.GetPublicSettingsAsync(new GetPublicSettingsGrpcRequest());
        Assert.Contains(publicList.Items, s => s.Key == publicKey);
        Assert.DoesNotContain(publicList.Items, s => s.Key == privateKey);

        var fetchedPublic = await configClient.GetPublicSettingByKeyAsync(
            new GetPublicSettingByKeyGrpcRequest { Key = publicKey });
        using (var doc = JsonDocument.Parse(fetchedPublic.ValueJson))
        {
            Assert.Equal("1.2.0", doc.RootElement.GetProperty("minVersion").GetString());
            Assert.False(doc.RootElement.GetProperty("force").GetBoolean());
        }

        var privateLookupEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await configClient.GetPublicSettingByKeyAsync(
                new GetPublicSettingByKeyGrpcRequest { Key = privateKey });
        });
        AssertRpcError(privateLookupEx, StatusCode.NotFound, "CONFIG.SETTING_NOT_FOUND");

        // 4. SuperAdmin updates the public setting -> Redis cache is invalidated immediately
        var updatedResp = await configClient.UpsertSystemSettingAsync(new UpsertSystemSettingGrpcRequest
        {
            Key = publicKey,
            ValueJson = "{\"minVersion\":\"2.0.0\",\"force\":true}",
            Description = "Mandatory security update",
            IsPublic = true,
            IpAddress = "10.40.0.1"
        }, headers: AuthHeaders(superAdminToken));
        Assert.Equal(publicSettingId.ToString("D"), updatedResp.SettingId);

        var fetchedAfterUpdate = await configClient.GetPublicSettingByKeyAsync(
            new GetPublicSettingByKeyGrpcRequest { Key = publicKey });
        using (var doc = JsonDocument.Parse(fetchedAfterUpdate.ValueJson))
        {
            Assert.Equal("2.0.0", doc.RootElement.GetProperty("minVersion").GetString());
            Assert.True(doc.RootElement.GetProperty("force").GetBoolean());
        }

        // 5. Moderator CAN read GetAllSettings (AdminOnlyPolicy) with prefix filter + Keyset Pagination
        var adminSettingsPage = await configClient.GetAllSettingsAsync(new GetAllSettingsGrpcRequest
        {
            KeyPrefix = "billing.secret_timeout",
            PageSize = 10
        }, headers: AuthHeaders(moderatorToken));
        var matchedPrivate = Assert.Single(adminSettingsPage.Items);
        Assert.Equal(privateKey, matchedPrivate.Key);
        Assert.False(matchedPrivate.IsPublic);

        // 6. SuperAdmin deletes the public setting -> removed from DB & Redis cache
        var deleteResp = await configClient.DeleteSystemSettingAsync(new DeleteSystemSettingGrpcRequest
        {
            Key = publicKey,
            Reason = "Deprecated flag",
            IpAddress = "10.40.0.1"
        }, headers: AuthHeaders(superAdminToken));
        Assert.True(deleteResp.Success);

        var deletedLookupEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await configClient.GetPublicSettingByKeyAsync(
                new GetPublicSettingByKeyGrpcRequest { Key = publicKey });
        });
        AssertRpcError(deletedLookupEx, StatusCode.NotFound, "CONFIG.SETTING_NOT_FOUND");

        var publicListAfterDelete = await configClient.GetPublicSettingsAsync(new GetPublicSettingsGrpcRequest());
        Assert.DoesNotContain(publicListAfterDelete.Items, s => s.Key == publicKey);

        // 7. Verify AdminAuditLog entries (Create, Update, Delete = 3 logs for publicSettingId)
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var logs = await db.AdminAuditLogs
                .AsNoTracking()
                .Where(l => l.TargetEntity == nameof(Domain.Entities.Configuration.SystemSetting) &&
                            l.TargetId == publicSettingId &&
                            l.ActionType == AdminActionType.UpdateSetting)
                .OrderBy(l => l.CreatedAtUtc)
                .ToListAsync();

            Assert.Equal(3, logs.Count);
            Assert.Null(logs[0].OldValueJson);
            Assert.NotNull(logs[1].OldValueJson);
            Assert.Equal("Deprecated flag", logs[2].Reason);
        }
    }
}