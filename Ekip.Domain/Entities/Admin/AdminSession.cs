using Ekip.Domain.Base;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Events.Admin;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Admin;

public class AdminSession : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public Guid AdminId { get; private set; }
    public string RefreshTokenHash { get; private set; }
    public string? PreviousRefreshTokenHash { get; private set; }
    public int TokenVersion { get; private set; } = 1;
    public string IpAddress { get; private set; }
    public string? UserAgent { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public bool IsRevoked { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }
    public SessionRevokeReason? RevokedReason { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private AdminSession()
    {
        RefreshTokenHash = null!;
        IpAddress = null!;
    }

    private AdminSession(
        Guid adminId,
        string refreshTokenHash,
        string ipAddress,
        string? userAgent,
        DateTime expiresAtUtc,
        DateTime createdAtUtc)
    {
        AdminId = adminId;
        RefreshTokenHash = refreshTokenHash;
        TokenVersion = 1;
        IpAddress = ipAddress;
        UserAgent = userAgent;
        ExpiresAtUtc = expiresAtUtc;
        IsRevoked = false;
        CreatedAtUtc = createdAtUtc;
    }

    public bool IsActiveAt(DateTime utcNow) => !IsRevoked && ExpiresAtUtc > utcNow;

    public static Result<AdminSession> Create(
        Guid adminId,
        string refreshTokenHash,
        string ipAddress,
        DateTime expiresAtUtc,
        DateTime utcNow,
        string? userAgent = null)
    {
        if (adminId == Guid.Empty)
            throw new ArgumentException("AdminId cannot be empty.", nameof(adminId));

        if (string.IsNullOrWhiteSpace(refreshTokenHash) || refreshTokenHash.Trim().Length > 256)
            return AdminErrors.InvalidRefreshToken;

        if (string.IsNullOrWhiteSpace(ipAddress) || ipAddress.Trim().Length > 64)
            return AdminErrors.InvalidIpAddress;

        if (expiresAtUtc <= utcNow)
            return AdminErrors.InvalidExpiration;

        var normalizedUserAgent = string.IsNullOrWhiteSpace(userAgent) ? null : userAgent.Trim();
        if (normalizedUserAgent is { Length: > 500 })
            return AdminErrors.InvalidUserAgent;

        return new AdminSession(
            adminId,
            refreshTokenHash.Trim(),
            ipAddress.Trim(),
            normalizedUserAgent,
            expiresAtUtc,
            utcNow);
    }

    public Result RotateRefreshToken(
        string newRefreshTokenHash,
        string currentIpAddress,
        DateTime newExpiresAtUtc,
        DateTime utcNow)
    {
        if (IsRevoked)
            return AdminErrors.SessionRevoked;

        if (ExpiresAtUtc <= utcNow)
            return AdminErrors.SessionExpired;

        if (string.IsNullOrWhiteSpace(currentIpAddress) || currentIpAddress.Trim().Length > 64)
            return AdminErrors.InvalidIpAddress;

        if (!string.Equals(IpAddress, currentIpAddress.Trim(), StringComparison.OrdinalIgnoreCase))
            return AdminErrors.SessionIpMismatch;

        if (string.IsNullOrWhiteSpace(newRefreshTokenHash) || newRefreshTokenHash.Trim().Length > 256)
            return AdminErrors.InvalidRefreshToken;

        var normalizedHash = newRefreshTokenHash.Trim();
        if (string.Equals(RefreshTokenHash, normalizedHash, StringComparison.Ordinal))
            return AdminErrors.InvalidRefreshToken;

        if (newExpiresAtUtc <= utcNow)
            return AdminErrors.InvalidExpiration;

        PreviousRefreshTokenHash = RefreshTokenHash;
        RefreshTokenHash = normalizedHash;
        TokenVersion++;
        ExpiresAtUtc = newExpiresAtUtc;

        return Result.Success();
    }

    public Result Revoke(SessionRevokeReason reason, DateTime utcNow)
    {
        if (!Enum.IsDefined(reason))
            return AdminErrors.InvalidActionType;

        if (IsRevoked)
            return Result.Success();

        IsRevoked = true;
        RevokedAtUtc = utcNow;
        RevokedReason = reason;
        TokenVersion++;

        return Result.Success();
    }

    public Result ReportTokenReuse(string ipAddress, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(ipAddress) || ipAddress.Trim().Length > 64)
            return AdminErrors.InvalidIpAddress;

        if (!IsRevoked)
        {
            IsRevoked = true;
            RevokedAtUtc = utcNow;
            RevokedReason = SessionRevokeReason.TokenReuseDetected;
            TokenVersion++;
        }

        AddDomainEvent(new AdminTokenReuseDetectedDomainEvent(Id, AdminId, ipAddress.Trim(), utcNow));
        return Result.Success();
    }
}