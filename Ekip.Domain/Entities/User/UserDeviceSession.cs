using Ekip.Domain.Base;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Events.User;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.User;

public class UserDeviceSession : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public Guid UserId { get; private set; }
    public string DeviceId { get; private set; }
    public DeviceType DeviceType { get; private set; }
    public string? DeviceName { get; private set; }
    public string? AppVersion { get; private set; }
    public string? FcmPushToken { get; private set; }
    public string RefreshTokenHash { get; private set; }
    public string? PreviousRefreshTokenHash { get; private set; }
    public int TokenVersion { get; private set; } = 1;
    public string? IpAddress { get; private set; }
    public DateTime LastActiveAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public bool IsRevoked { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }
    public SessionRevokeReason? RevokedReason { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private UserDeviceSession()
    {
        DeviceId = null!;
        RefreshTokenHash = null!;
    }

    private UserDeviceSession(
        Guid userId,
        string deviceId,
        DeviceType deviceType,
        string? deviceName,
        string? appVersion,
        string? fcmPushToken,
        string refreshTokenHash,
        string? ipAddress,
        DateTime expiresAtUtc,
        DateTime utcNow)
    {
        UserId = userId;
        DeviceId = deviceId;
        DeviceType = deviceType;
        DeviceName = deviceName;
        AppVersion = appVersion;
        FcmPushToken = fcmPushToken;
        RefreshTokenHash = refreshTokenHash;
        TokenVersion = 1;
        IpAddress = ipAddress;
        LastActiveAtUtc = utcNow;
        ExpiresAtUtc = expiresAtUtc;
        IsRevoked = false;
    }

    public bool IsActiveAt(DateTime utcNow) => !IsRevoked && ExpiresAtUtc > utcNow;

    public static Result<UserDeviceSession> Create(
        Guid userId,
        string deviceId,
        DeviceType deviceType,
        string refreshTokenHash,
        DateTime expiresAtUtc,
        DateTime utcNow,
        string? deviceName = null,
        string? appVersion = null,
        string? fcmPushToken = null,
        string? ipAddress = null)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        if (string.IsNullOrWhiteSpace(deviceId) || deviceId.Trim().Length > 128)
            return AuthErrors.InvalidDeviceId;

        if (!Enum.IsDefined(deviceType))
            return AuthErrors.InvalidDeviceType;

        if (string.IsNullOrWhiteSpace(refreshTokenHash) || refreshTokenHash.Trim().Length > 256)
            return AuthErrors.InvalidRefreshToken;

        if (expiresAtUtc <= utcNow)
            return AuthErrors.InvalidExpiration;

        var normalizedDeviceName = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName.Trim();
        if (normalizedDeviceName is { Length: > 150 })
            return AuthErrors.InvalidDeviceName;

        var normalizedAppVersion = string.IsNullOrWhiteSpace(appVersion) ? null : appVersion.Trim();
        if (normalizedAppVersion is { Length: > 30 })
            return AuthErrors.InvalidAppVersion;

        var normalizedPushToken = string.IsNullOrWhiteSpace(fcmPushToken) ? null : fcmPushToken.Trim();
        if (normalizedPushToken is { Length: > 512 })
            return AuthErrors.InvalidPushToken;

        var normalizedIp = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim();
        if (normalizedIp is { Length: > 64 })
            return AuthErrors.InvalidIpAddress;

        var session = new UserDeviceSession(
            userId,
            deviceId.Trim(),
            deviceType,
            normalizedDeviceName,
            normalizedAppVersion,
            normalizedPushToken,
            refreshTokenHash.Trim(),
            normalizedIp,
            expiresAtUtc,
            utcNow);

        session.AddDomainEvent(new UserLoggedInFromNewDeviceDomainEvent(
            session.Id,
            session.UserId,
            session.DeviceId,
            session.DeviceType,
            session.DeviceName,
            session.IpAddress,
            utcNow));

        return session;
    }

    public Result ReactivateForLogin(
        DeviceType deviceType,
        string newRefreshTokenHash,
        DateTime newExpiresAtUtc,
        DateTime utcNow,
        string? deviceName = null,
        string? appVersion = null,
        string? fcmPushToken = null,
        string? ipAddress = null)
    {
        if (!Enum.IsDefined(deviceType))
            return AuthErrors.InvalidDeviceType;

        if (string.IsNullOrWhiteSpace(newRefreshTokenHash) || newRefreshTokenHash.Trim().Length > 256)
            return AuthErrors.InvalidRefreshToken;

        if (newExpiresAtUtc <= utcNow)
            return AuthErrors.InvalidExpiration;

        var normalizedDeviceName = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName.Trim();
        if (normalizedDeviceName is { Length: > 150 })
            return AuthErrors.InvalidDeviceName;

        var normalizedAppVersion = string.IsNullOrWhiteSpace(appVersion) ? null : appVersion.Trim();
        if (normalizedAppVersion is { Length: > 30 })
            return AuthErrors.InvalidAppVersion;

        var normalizedPushToken = string.IsNullOrWhiteSpace(fcmPushToken) ? null : fcmPushToken.Trim();
        if (normalizedPushToken is { Length: > 512 })
            return AuthErrors.InvalidPushToken;

        var normalizedIp = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim();
        if (normalizedIp is { Length: > 64 })
            return AuthErrors.InvalidIpAddress;

        DeviceType = deviceType;
        DeviceName = normalizedDeviceName ?? DeviceName;
        AppVersion = normalizedAppVersion ?? AppVersion;
        FcmPushToken = normalizedPushToken ?? FcmPushToken;
        PreviousRefreshTokenHash = null;
        RefreshTokenHash = newRefreshTokenHash.Trim();
        TokenVersion++;
        IpAddress = normalizedIp;
        LastActiveAtUtc = utcNow;
        ExpiresAtUtc = newExpiresAtUtc;
        IsRevoked = false;
        RevokedAtUtc = null;
        RevokedReason = null;

        return Result.Success();
    }

    public Result RotateRefreshToken(
        string newRefreshTokenHash,
        string? ipAddress,
        DateTime newExpiresAtUtc,
        DateTime utcNow)
    {
        if (IsRevoked)
            return AuthErrors.SessionRevoked;

        if (ExpiresAtUtc <= utcNow)
            return AuthErrors.SessionExpired;

        if (string.IsNullOrWhiteSpace(newRefreshTokenHash) || newRefreshTokenHash.Trim().Length > 256)
            return AuthErrors.InvalidRefreshToken;

        var normalizedHash = newRefreshTokenHash.Trim();
        if (string.Equals(RefreshTokenHash, normalizedHash, StringComparison.Ordinal))
            return AuthErrors.InvalidRefreshToken;

        if (newExpiresAtUtc <= utcNow)
            return AuthErrors.InvalidExpiration;

        var normalizedIp = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim();
        if (normalizedIp is { Length: > 64 })
            return AuthErrors.InvalidIpAddress;

        PreviousRefreshTokenHash = RefreshTokenHash;
        RefreshTokenHash = normalizedHash;
        TokenVersion++;
        IpAddress = normalizedIp ?? IpAddress;
        LastActiveAtUtc = utcNow;
        ExpiresAtUtc = newExpiresAtUtc;

        return Result.Success();
    }

    public Result Revoke(SessionRevokeReason reason, DateTime utcNow)
    {
        if (!Enum.IsDefined(reason))
            return AuthErrors.InvalidRevokeReason;

        if (IsRevoked)
            return Result.Success();

        IsRevoked = true;
        FcmPushToken = null;
        RevokedAtUtc = utcNow;
        RevokedReason = reason;
        TokenVersion++;

        AddDomainEvent(new UserSessionRevokedDomainEvent(Id, UserId, reason, utcNow));
        return Result.Success();
    }

    public Result ReportTokenReuse(string? ipAddress, DateTime utcNow)
    {
        var normalizedIp = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim();
        if (normalizedIp is { Length: > 64 })
            return AuthErrors.InvalidIpAddress;

        if (!IsRevoked)
        {
            IsRevoked = true;
            RevokedAtUtc = utcNow;
            FcmPushToken = null;
            RevokedReason = SessionRevokeReason.TokenReuseDetected;
            TokenVersion++;
        }

        AddDomainEvent(new UserTokenReuseDetectedDomainEvent(Id, UserId, normalizedIp, utcNow));
        return Result.Success();
    }

    public Result UpdatePushToken(string? fcmPushToken)
    {
        if (IsRevoked)
            return AuthErrors.SessionRevoked;

        var normalizedPushToken = string.IsNullOrWhiteSpace(fcmPushToken) ? null : fcmPushToken.Trim();
        if (normalizedPushToken is { Length: > 512 })
            return AuthErrors.InvalidPushToken;

        FcmPushToken = normalizedPushToken;
        return Result.Success();
    }
}