using Ekip.Api.Grpc.Admin;
using Ekip.Api.Grpc.User;
using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.User;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.Admin;

[Collection("IntegrationTests")]
public sealed class AdminTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private const string AdminPassword = "AdminSuperSecret123!";
    private const string UserPassword = "StrongPassword123!";

    private static Metadata AuthHeaders(string accessToken) =>
        new() { { "Authorization", $"Bearer {accessToken}" } };

    private async Task<(Guid AdminId, string UserName)> SeedAdminAsync(
        AdminRole role,
        IEnumerable<string>? allowedIps = null,
        IEnumerable<string>? permissions = null)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var userName = $"adm_{suffix}";
        var email = $"adm_{suffix}@ekip.app";
        var hash = await hasher.HashAsync(AdminPassword);

        var admin = AdminAccount.Create(
            userName,
            email,
            "Root",
            "Admin",
            hash,
            role,
            DateTime.UtcNow,
            allowedIps,
            permissions).Value;

        db.AdminAccounts.Add(admin);
        await db.SaveChangesAsync();

        return (admin.Id, admin.UserName);
    }

    [Fact]
    public async Task ZeroTrustIsolation_UserJwtRejectedOnAdmin_2FA_Lockout_And_IpWhitelist_ShouldWork()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);

        // 1. Register & login a regular user and verify user JWT is REJECTED on AdminOnly endpoint
        var userId = await RegisterTestUserAsync(userClient, "reg_usr");
        string regularUsername;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            regularUsername = (await db.UserAccounts.SingleAsync(u => u.Id == userId)).Username.Value;
        }

        var userLogin = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = regularUsername,
            Password = UserPassword,
            DeviceId = "usr-dev-1",
            DeviceType = (int)DeviceType.Android
        });

        var userTokenOnAdminEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await adminClient.GetCurrentAdminProfileAsync(
                new GetCurrentAdminProfileGrpcRequest(),
                headers: AuthHeaders(userLogin.AccessToken));
        });
        Assert.Equal(StatusCode.Unauthenticated, userTokenOnAdminEx.StatusCode);

        // 2. Seed SuperAdmin with IP whitelist
        var (adminId, adminUserName) = await SeedAdminAsync(
            AdminRole.SuperAdmin,
            allowedIps: ["10.10.10.10"],
            permissions: ["users.manage", "audit.read"]);

        // Disallowed IP must be rejected with ADMIN.IP_NOT_ALLOWED
        var disallowedIpEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
            {
                UserName = adminUserName,
                Password = AdminPassword,
                IpAddress = "192.168.1.99"
            });
        });
        AssertRpcError(disallowedIpEx, StatusCode.PermissionDenied, "ADMIN.IP_NOT_ALLOWED");

        // 3. Login from allowed IP -> RequiresTwoFactorSetup = true
        var firstLogin = await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
        {
            UserName = adminUserName,
            Password = AdminPassword,
            IpAddress = "10.10.10.10",
            UserAgent = "AdminConsole/1.0"
        });

        Assert.Equal(adminId.ToString("D"), firstLogin.AdminId);
        Assert.True(firstLogin.RequiresTwoFactorSetup);

        // 4. Setup & activate TOTP 2FA
        var setup2Fa = await adminClient.SetupAdminTwoFactorAsync(
            new SetupAdminTwoFactorGrpcRequest(),
            headers: AuthHeaders(firstLogin.AccessToken));

        Assert.False(string.IsNullOrWhiteSpace(setup2Fa.TotpSecret));
        Assert.StartsWith("otpauth://totp/EkipAdmin:", setup2Fa.OtpAuthUri, StringComparison.Ordinal);

        string validTotpCode;
        using (var scope = Factory.Services.CreateScope())
        {
            var totpService = scope.ServiceProvider.GetRequiredService<ITotpService>();
            validTotpCode = totpService.ComputeCode(setup2Fa.TotpSecret, DateTime.UtcNow);
        }

        var activateResp = await adminClient.ActivateAdminTwoFactorAsync(
            new ActivateAdminTwoFactorGrpcRequest { TotpCode = validTotpCode },
            headers: AuthHeaders(firstLogin.AccessToken));
        Assert.True(activateResp.Success);

        // 5. Subsequent login without TOTP fails with ADMIN.TWO_FACTOR_REQUIRED
        var missingTotpEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
            {
                UserName = adminUserName,
                Password = AdminPassword,
                IpAddress = "10.10.10.10"
            });
        });
        AssertRpcError(missingTotpEx, StatusCode.Unauthenticated, "ADMIN.TWO_FACTOR_REQUIRED");

        // Login with valid TOTP succeeds
        var mfaLogin = await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
        {
            UserName = adminUserName,
            Password = AdminPassword,
            TotpCode = validTotpCode,
            IpAddress = "10.10.10.10"
        });
        Assert.False(mfaLogin.RequiresTwoFactorSetup);

        // 6. Brute-force lockout after 5 failed password attempts
        var (_, lockAdminUserName) = await SeedAdminAsync(AdminRole.Moderator);
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var badEx = await Assert.ThrowsAsync<RpcException>(async () =>
            {
                await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
                {
                    UserName = lockAdminUserName,
                    Password = "WrongPassword!",
                    IpAddress = "10.0.0.1"
                });
            });
            AssertRpcError(badEx, StatusCode.Unauthenticated, "ADMIN.INVALID_CREDENTIALS");
        }

        var lockedEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
            {
                UserName = lockAdminUserName,
                Password = "WrongPassword!",
                IpAddress = "10.0.0.1"
            });
        });
        AssertRpcError(lockedEx, StatusCode.PermissionDenied, "ADMIN.ACCOUNT_LOCKED");

        // Even with correct password while locked, login must remain blocked
        var stillLockedEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
            {
                UserName = lockAdminUserName,
                Password = AdminPassword,
                IpAddress = "10.0.0.1"
            });
        });
        AssertRpcError(stillLockedEx, StatusCode.PermissionDenied, "ADMIN.ACCOUNT_LOCKED");
    }

    [Fact]
    public async Task AdminSession_RtrTokenReuse_And_IpMismatch_ShouldRevokeSessions()
    {
        using var channel = CreateGrpcChannel();
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);

        var (adminId, adminUserName) = await SeedAdminAsync(AdminRole.SuperAdmin);

        var s1 = await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
        {
            UserName = adminUserName,
            Password = AdminPassword,
            IpAddress = "10.20.0.1"
        });

        var s2 = await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
        {
            UserName = adminUserName,
            Password = AdminPassword,
            IpAddress = "10.20.0.2"
        });

        // 1. Refresh from a DIFFERENT IP revokes session immediately with ADMIN.SESSION_IP_MISMATCH
        var ipMismatchEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await adminClient.AdminRefreshTokenAsync(new AdminRefreshTokenGrpcRequest
            {
                RefreshToken = s2.RefreshToken,
                IpAddress = "10.20.0.99"
            });
        });
        AssertRpcError(ipMismatchEx, StatusCode.Unauthenticated, "ADMIN.SESSION_IP_MISMATCH");

        // 2. Legitimate refresh on s1
        var rotated = await adminClient.AdminRefreshTokenAsync(new AdminRefreshTokenGrpcRequest
        {
            RefreshToken = s1.RefreshToken,
            IpAddress = "10.20.0.1"
        });
        Assert.Equal(2, rotated.TokenVersion);

        // 3. Replay old token (also verify DB fallback by clearing Redis first)
        using (var scope = Factory.Services.CreateScope())
        {
            var tokenService = scope.ServiceProvider.GetRequiredService<IAdminTokenService>();
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            var oldHash = tokenService.HashRefreshToken(s1.RefreshToken);
            await cache.RemoveAsync(RedisSchemaKey.AdminUsedRefreshToken(oldHash));
        }

        var reuseEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await adminClient.AdminRefreshTokenAsync(new AdminRefreshTokenGrpcRequest
            {
                RefreshToken = s1.RefreshToken,
                IpAddress = "10.20.0.1"
            });
        });
        AssertRpcError(reuseEx, StatusCode.Unauthenticated, "ADMIN.TOKEN_REUSE_DETECTED");

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var sessions = await db.AdminSessions.AsNoTracking().Where(s => s.AdminId == adminId).ToListAsync();
            Assert.Equal(2, sessions.Count);
            Assert.All(sessions, s => Assert.True(s.IsRevoked));
        }
    }

    [Fact]
    public async Task SuperAdminPolicy_ModeratorRestrictions_UserBan_And_AuditLogs_ShouldWork()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);

        var (superAdminId, superAdminName) = await SeedAdminAsync(AdminRole.SuperAdmin);
        var superLogin = await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
        {
            UserName = superAdminName,
            Password = AdminPassword,
            IpAddress = "10.30.0.1"
        });

        // 1. SuperAdmin creates a Moderator
        var modUsername = $"mod_{Guid.NewGuid():N}"[..16];
        var createModResp = await adminClient.CreateAdminAccountAsync(new CreateAdminAccountGrpcRequest
        {
            UserName = modUsername,
            Email = $"{modUsername}@ekip.app",
            FirstName = "Mod",
            LastName = "User",
            Password = AdminPassword,
            Role = (int)AdminRole.Moderator,
            Permissions = { "users.ban", "audit.read" },
            IpAddress = "10.30.0.1"
        }, headers: AuthHeaders(superLogin.AccessToken));

        var modId = Guid.Parse(createModResp.AdminId);

        var modLogin = await adminClient.AdminLoginAsync(new AdminLoginGrpcRequest
        {
            UserName = modUsername,
            Password = AdminPassword,
            IpAddress = "10.30.0.2"
        });

        // 2. Moderator CANNOT call SuperAdminOnly endpoints
        var forbiddenCreateEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await adminClient.CreateAdminAccountAsync(new CreateAdminAccountGrpcRequest
            {
                UserName = "unauthorized_adm",
                Email = "unauth@ekip.app",
                FirstName = "Bad",
                LastName = "Actor",
                Password = AdminPassword,
                Role = (int)AdminRole.SupportAgent
            }, headers: AuthHeaders(modLogin.AccessToken));
        });
        Assert.Equal(StatusCode.PermissionDenied, forbiddenCreateEx.StatusCode);

        // 3. Register & login a regular user, then Moderator bans them -> user sessions revoked + AuditLog written
        var targetUserId = await RegisterTestUserAsync(userClient, "ban_tgt");
        string targetUsername;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            targetUsername = (await db.UserAccounts.SingleAsync(u => u.Id == targetUserId)).Username.Value;
        }

        var targetLogin = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = targetUsername,
            Password = UserPassword,
            DeviceId = "ban-dev-1",
            DeviceType = (int)DeviceType.Android
        });

        await adminClient.ChangeUserAccountStatusAsync(new ChangeUserAccountStatusGrpcRequest
        {
            TargetUserId = targetUserId.ToString("D"),
            NewStatus = (int)UserAccountStatus.Banned,
            Reason = "Repeated harassment",
            IpAddress = "10.30.0.2"
        }, headers: AuthHeaders(modLogin.AccessToken));

        // Banned user's refresh token must now fail with AUTH.SESSION_REVOKED
        var revokedUserRefreshEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.RefreshTokenAsync(new RefreshTokenGrpcRequest
            {
                RefreshToken = targetLogin.RefreshToken
            });
        });
        AssertRpcError(revokedUserRefreshEx, StatusCode.Unauthenticated, "AUTH.SESSION_REVOKED");

        // 4. SuperAdmin updates Moderator access & deactivates Moderator -> Moderator session revoked
        await adminClient.UpdateAdminAccessAsync(new UpdateAdminAccessGrpcRequest
        {
            TargetAdminId = modId.ToString("D"),
            Role = (int)AdminRole.Moderator,
            Permissions = { "users.ban" },
            IsActive = true,
            Reason = "Scoped down permissions",
            IpAddress = "10.30.0.1"
        }, headers: AuthHeaders(superLogin.AccessToken));

        await adminClient.DeactivateAdminAccountAsync(new DeactivateAdminAccountGrpcRequest
        {
            TargetAdminId = modId.ToString("D"),
            Reason = "Offboarding",
            IpAddress = "10.30.0.1"
        }, headers: AuthHeaders(superLogin.AccessToken));

        // 5. Query AuditLogs with Keyset Pagination
        var auditPage1 = await adminClient.GetAdminAuditLogsAsync(new GetAdminAuditLogsGrpcRequest
        {
            PageSize = 2
        }, headers: AuthHeaders(superLogin.AccessToken));

        Assert.Equal(2, auditPage1.Items.Count);
        Assert.True(auditPage1.HasMore);
        Assert.True(auditPage1.HasNextCursor);

        var modBanLogs = await adminClient.GetAdminAuditLogsAsync(new GetAdminAuditLogsGrpcRequest
        {
            AdminId = modId.ToString("D"),
            ActionType = (int)AdminActionType.BanUser,
            PageSize = 10
        }, headers: AuthHeaders(superLogin.AccessToken));

        var banLog = Assert.Single(modBanLogs.Items);
        Assert.Equal(targetUserId.ToString("D"), banLog.TargetId);
        Assert.Equal("Repeated harassment", banLog.Reason);
        Assert.Equal("10.30.0.2", banLog.AdminIpAddress);

        Assert.NotEqual(Guid.Empty, superAdminId);
    }
}