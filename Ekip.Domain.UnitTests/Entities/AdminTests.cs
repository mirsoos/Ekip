using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Events.Admin;
using Ekip.Domain.UnitTests.Helpers;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class AdminTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void AdminAccount_Create_Whitelist_Permissions_Lockout_And_2FA_Should_Work()
    {
        ResultAssert.Failure(
            AdminAccount.Create("a", "admin@ekip.app", "Ali", "Admin", "hash", AdminRole.SuperAdmin, UtcNow),
            AdminErrors.InvalidUsername);

        ResultAssert.Failure(
            AdminAccount.Create("superadmin", "bad-email", "Ali", "Admin", "hash", AdminRole.SuperAdmin, UtcNow),
            AdminErrors.InvalidEmail);

        ResultAssert.Failure(
            AdminAccount.Create("superadmin", "admin@ekip.app", "Ali", "Admin", "hash", (AdminRole)99, UtcNow),
            AdminErrors.InvalidRole);

        ResultAssert.Failure(
            AdminAccount.Create("superadmin", "admin@ekip.app", "Ali", "Admin", "hash", AdminRole.Moderator, UtcNow,
                allowedIps: ["not-an-ip"]),
            AdminErrors.InvalidIpAddress);

        var admin = ResultAssert.Success(AdminAccount.Create(
            "  SuperAdmin_1  ",
            "  ADMIN@EKIP.APP ",
            "  Ali ",
            " Rezaei ",
            "argon2_hash_value",
            AdminRole.SuperAdmin,
            UtcNow,
            allowedIps: ["10.0.0.1", "10.0.0.1", "192.168.1.5"],
            permissions: ["Users.Ban", "users.ban", "Audit.Read"]));

        Assert.Equal("superadmin_1", admin.UserName);
        Assert.Equal("admin@ekip.app", admin.Email);
        Assert.Equal(2, admin.AllowedIps.Count);
        Assert.Equal(2, admin.Permissions.Count);
        Assert.True(admin.IsIpAllowed("10.0.0.1"));
        Assert.False(admin.IsIpAllowed("8.8.8.8"));
        ResultAssert.HasDomainEvent<AdminAccountCreatedDomainEvent>(admin);

        // Lockout after 5 failed attempts
        for (var i = 0; i < 4; i++)
        {
            admin.RecordFailedLogin(UtcNow.AddSeconds(i));
            Assert.False(admin.IsLockedOutAt(UtcNow.AddSeconds(i)));
        }

        admin.RecordFailedLogin(UtcNow.AddSeconds(5));
        Assert.True(admin.IsLockedOutAt(UtcNow.AddSeconds(10)));
        Assert.False(admin.IsLockedOutAt(UtcNow.AddMinutes(16)));
        ResultAssert.HasDomainEvent<AdminAccountLockedDomainEvent>(admin);

        admin.RecordSuccessfulLogin(UtcNow.AddMinutes(16));
        Assert.Equal(0, admin.FailedLoginAttempts);
        Assert.Null(admin.LockedUntilUtc);

        // 2FA setup & activation
        ResultAssert.Failure(admin.ActivateTwoFactor(), AdminErrors.TwoFactorNotConfigured);
        ResultAssert.Success(admin.ConfigureTotpSecret("JBSWY3DPEHPK3PXP"));
        ResultAssert.Success(admin.ActivateTwoFactor());
        Assert.True(admin.IsTwoFactorActivated);
        ResultAssert.Failure(admin.ActivateTwoFactor(), AdminErrors.TwoFactorAlreadyActivated);
    }

    [Fact]
    public void AdminSession_Rotation_IpMismatch_Revoke_And_TokenReuse_Should_Enforce_Security()
    {
        Assert.Throws<ArgumentException>(() =>
            AdminSession.Create(Guid.Empty, "hash", "10.0.0.1", UtcNow.AddHours(24), UtcNow));

        var adminId = Guid.CreateVersion7();
        var session = ResultAssert.Success(AdminSession.Create(
            adminId, "hash_1", "10.0.0.1", UtcNow.AddHours(24), UtcNow, "Mozilla/5.0"));

        // IP mismatch rejected
        ResultAssert.Failure(
            session.RotateRefreshToken("hash_2", "10.0.0.99", UtcNow.AddHours(24), UtcNow.AddMinutes(5)),
            AdminErrors.SessionIpMismatch);

        // Valid rotation
        ResultAssert.Success(
            session.RotateRefreshToken("hash_2", "10.0.0.1", UtcNow.AddHours(24), UtcNow.AddMinutes(5)));
        Assert.Equal("hash_1", session.PreviousRefreshTokenHash);
        Assert.Equal("hash_2", session.RefreshTokenHash);
        Assert.Equal(2, session.TokenVersion);

        // Revoke + TokenReuse event
        ResultAssert.Success(session.Revoke(SessionRevokeReason.UserLogout, UtcNow.AddMinutes(10)));
        Assert.True(session.IsRevoked);

        ResultAssert.Success(session.ReportTokenReuse("203.0.113.10", UtcNow.AddMinutes(11)));
        ResultAssert.HasDomainEvent<AdminTokenReuseDetectedDomainEvent>(session);
    }

    [Fact]
    public void AdminAuditLog_Create_Should_Enforce_Guards_And_Boundaries()
    {
        var adminId = Guid.CreateVersion7();
        var targetId = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() =>
            AdminAuditLog.Create(Guid.Empty, AdminActionType.BanUser, "UserAccount", targetId, "{}", "10.0.0.1", UtcNow));

        ResultAssert.Failure(
            AdminAuditLog.Create(adminId, (AdminActionType)99, "UserAccount", targetId, "{}", "10.0.0.1", UtcNow),
            AdminErrors.InvalidActionType);

        ResultAssert.Failure(
            AdminAuditLog.Create(adminId, AdminActionType.BanUser, "UserAccount", Guid.Empty, "{}", "10.0.0.1", UtcNow),
            AdminErrors.InvalidTargetId);

        ResultAssert.Failure(
            AdminAuditLog.Create(adminId, AdminActionType.BanUser, "UserAccount", targetId, "   ", "10.0.0.1", UtcNow),
            AdminErrors.InvalidJsonPayload);

        var log = ResultAssert.Success(AdminAuditLog.Create(
            adminId, AdminActionType.BanUser, "UserAccount", targetId, "{\"status\":\"Banned\"}", "10.0.0.1", UtcNow,
            oldValueJson: "{\"status\":\"Active\"}", reason: "Policy breach"));

        Assert.Equal(AdminActionType.BanUser, log.ActionType);
        Assert.Equal("Policy breach", log.Reason);
    }
}