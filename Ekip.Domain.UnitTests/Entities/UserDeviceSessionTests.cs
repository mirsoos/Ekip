using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Events.User;
using Ekip.Domain.UnitTests.Helpers;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class UserDeviceSessionTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime DefaultExpiry = UtcNow.AddDays(30);

    private static UserDeviceSession CreateValidSession(string? fcmPushToken = "push_token_1") =>
        ResultAssert.Success(UserDeviceSession.Create(
            userId: Guid.CreateVersion7(),
            deviceId: "  device-hw-001  ",
            deviceType: DeviceType.Android,
            refreshTokenHash: "hash_initial_001",
            expiresAtUtc: DefaultExpiry,
            utcNow: UtcNow,
            deviceName: "  Pixel 9  ",
            appVersion: "  2.0.1  ",
            fcmPushToken: fcmPushToken,
            ipAddress: "  192.168.1.50  "));

    [Fact]
    public void Create_GuardClause_And_Boundaries_Should_Be_Enforced()
    {
        Assert.Throws<ArgumentException>(() => UserDeviceSession.Create(
            Guid.Empty, "dev-1", DeviceType.Android, "hash-1", DefaultExpiry, UtcNow));

        var userId = Guid.CreateVersion7();

        ResultAssert.Failure(
            UserDeviceSession.Create(userId, "   ", DeviceType.Android, "hash", DefaultExpiry, UtcNow),
            AuthErrors.InvalidDeviceId);
        ResultAssert.Failure(
            UserDeviceSession.Create(userId, new string('d', 129), DeviceType.Android, "hash", DefaultExpiry, UtcNow),
            AuthErrors.InvalidDeviceId);
        ResultAssert.Failure(
            UserDeviceSession.Create(userId, "dev-1", (DeviceType)99, "hash", DefaultExpiry, UtcNow),
            AuthErrors.InvalidDeviceType);
        ResultAssert.Failure(
            UserDeviceSession.Create(userId, "dev-1", DeviceType.Ios, "   ", DefaultExpiry, UtcNow),
            AuthErrors.InvalidRefreshToken);
        ResultAssert.Failure(
            UserDeviceSession.Create(userId, "dev-1", DeviceType.Ios, new string('h', 257), DefaultExpiry, UtcNow),
            AuthErrors.InvalidRefreshToken);
        ResultAssert.Failure(
            UserDeviceSession.Create(userId, "dev-1", DeviceType.Ios, "hash", UtcNow, UtcNow),
            AuthErrors.InvalidExpiration);
        ResultAssert.Failure(
            UserDeviceSession.Create(userId, "dev-1", DeviceType.Ios, "hash", DefaultExpiry, UtcNow, deviceName: new string('n', 151)),
            AuthErrors.InvalidDeviceName);
        ResultAssert.Failure(
            UserDeviceSession.Create(userId, "dev-1", DeviceType.Ios, "hash", DefaultExpiry, UtcNow, appVersion: new string('v', 31)),
            AuthErrors.InvalidAppVersion);
        ResultAssert.Failure(
            UserDeviceSession.Create(userId, "dev-1", DeviceType.Ios, "hash", DefaultExpiry, UtcNow, fcmPushToken: new string('p', 513)),
            AuthErrors.InvalidPushToken);
        ResultAssert.Failure(
            UserDeviceSession.Create(userId, "dev-1", DeviceType.Ios, "hash", DefaultExpiry, UtcNow, ipAddress: new string('i', 65)),
            AuthErrors.InvalidIpAddress);

        var session = CreateValidSession();
        Assert.Equal("device-hw-001", session.DeviceId);
        Assert.Equal("Pixel 9", session.DeviceName);
        Assert.Equal("2.0.1", session.AppVersion);
        Assert.Equal("192.168.1.50", session.IpAddress);
        Assert.Equal(1, session.TokenVersion);
        Assert.False(session.IsRevoked);
        Assert.True(session.IsActiveAt(UtcNow));
        Assert.False(session.IsActiveAt(DefaultExpiry));

        var ev = ResultAssert.HasDomainEvent<UserLoggedInFromNewDeviceDomainEvent>(session);
        Assert.Equal(session.Id, ev.SessionId);
        Assert.Equal(session.UserId, ev.UserId);
    }

    [Fact]
    public void RotateRefreshToken_Should_Track_PreviousHash_Increment_Version_And_Reject_Invalid_States()
    {
        var session = CreateValidSession();
        var rotateTime = UtcNow.AddHours(1);
        var newExpiry = rotateTime.AddDays(30);

        // Same hash rejected
        ResultAssert.Failure(
            session.RotateRefreshToken("hash_initial_001", "10.0.0.1", newExpiry, rotateTime),
            AuthErrors.InvalidRefreshToken);

        // Expired session rejected
        ResultAssert.Failure(
            session.RotateRefreshToken("hash_new_002", "10.0.0.1", DefaultExpiry.AddDays(30), DefaultExpiry),
            AuthErrors.SessionExpired);

        // Valid rotation
        ResultAssert.Success(session.RotateRefreshToken("hash_new_002", "10.0.0.2", newExpiry, rotateTime));
        Assert.Equal("hash_initial_001", session.PreviousRefreshTokenHash);
        Assert.Equal("hash_new_002", session.RefreshTokenHash);
        Assert.Equal(2, session.TokenVersion);
        Assert.Equal("10.0.0.2", session.IpAddress);
        Assert.Equal(rotateTime, session.LastActiveAtUtc);
        Assert.Equal(newExpiry, session.ExpiresAtUtc);

        // Revoked session rejected
        ResultAssert.Success(session.Revoke(SessionRevokeReason.UserLogout, rotateTime.AddMinutes(5)));
        ResultAssert.Failure(
            session.RotateRefreshToken("hash_new_003", "10.0.0.3", newExpiry.AddDays(1), rotateTime.AddMinutes(6)),
            AuthErrors.SessionRevoked);
    }

    [Fact]
    public void ReactivateForLogin_Should_Reset_Revocation_Clear_PreviousHash_And_Increment_Version()
    {
        var session = CreateValidSession("initial_push");
        ResultAssert.Success(session.RotateRefreshToken("hash_2", "10.0.0.1", UtcNow.AddDays(31), UtcNow.AddHours(1)));
        ResultAssert.Success(session.Revoke(SessionRevokeReason.UserLogout, UtcNow.AddHours(2)));

        Assert.True(session.IsRevoked);
        Assert.Null(session.FcmPushToken);

        var reLoginTime = UtcNow.AddHours(3);
        var reLoginExpiry = reLoginTime.AddDays(30);

        ResultAssert.Success(session.ReactivateForLogin(
            deviceType: DeviceType.Android,
            newRefreshTokenHash: "hash_3",
            newExpiresAtUtc: reLoginExpiry,
            utcNow: reLoginTime,
            deviceName: null, // preserves existing DeviceName
            appVersion: "2.1.0",
            fcmPushToken: "new_push_token",
            ipAddress: "10.0.0.9"));

        Assert.False(session.IsRevoked);
        Assert.Null(session.RevokedAtUtc);
        Assert.Null(session.RevokedReason);
        Assert.Null(session.PreviousRefreshTokenHash);
        Assert.Equal("hash_3", session.RefreshTokenHash);
        Assert.Equal(4, session.TokenVersion);
        Assert.Equal("Pixel 9", session.DeviceName);
        Assert.Equal("2.1.0", session.AppVersion);
        Assert.Equal("new_push_token", session.FcmPushToken);
        Assert.True(session.IsActiveAt(reLoginTime));
    }

    [Fact]
    public void Revoke_ReportTokenReuse_And_UpdatePushToken_Should_Enforce_Rules()
    {
        var session = CreateValidSession("push_before_revoke");

        ResultAssert.Failure(session.Revoke((SessionRevokeReason)99, UtcNow), AuthErrors.InvalidRevokeReason);

        ResultAssert.Success(session.UpdatePushToken("  updated_push  "));
        Assert.Equal("updated_push", session.FcmPushToken);

        ResultAssert.Failure(session.UpdatePushToken(new string('p', 513)), AuthErrors.InvalidPushToken);

        // Revoke is idempotent and clears push token
        var revokeTime = UtcNow.AddMinutes(10);
        ResultAssert.Success(session.Revoke(SessionRevokeReason.UserRevokedSession, revokeTime));
        ResultAssert.Success(session.Revoke(SessionRevokeReason.UserLogout, revokeTime.AddMinutes(1)));

        Assert.True(session.IsRevoked);
        Assert.Equal(SessionRevokeReason.UserRevokedSession, session.RevokedReason);
        Assert.Null(session.FcmPushToken);
        Assert.Single(session.DomainEvents.OfType<UserSessionRevokedDomainEvent>());

        // Cannot update push token on revoked session
        ResultAssert.Failure(session.UpdatePushToken("another_push"), AuthErrors.SessionRevoked);

        // ReportTokenReuse still records UserTokenReuseDetectedDomainEvent even if already revoked
        ResultAssert.Success(session.ReportTokenReuse("203.0.113.5", revokeTime.AddMinutes(2)));
        var reuseEv = ResultAssert.HasDomainEvent<UserTokenReuseDetectedDomainEvent>(session);
        Assert.Equal(session.Id, reuseEv.SessionId);
        Assert.Equal("203.0.113.5", reuseEv.IpAddress);
    }
}