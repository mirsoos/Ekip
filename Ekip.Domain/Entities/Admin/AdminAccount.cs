using System.Net;
using Ekip.Domain.Base;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Events.Admin;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Domain.Entities.Admin;

public class AdminAccount : BaseEntity, IAggregateRoot, IAuditableEntity, ISoftDeletable
{
    public string UserName { get; private set; }
    public string Email { get; private set; }
    public string FirstName { get; private set; }
    public string LastName { get; private set; }
    public string PasswordHash { get; private set; }
    public AdminRole Role { get; private set; }
    public string? TotpSecret { get; private set; }
    public bool IsTwoFactorActivated { get; private set; }
    public int FailedLoginAttempts { get; private set; }
    public DateTime? LockedUntilUtc { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime? LastLoginAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }

    private readonly List<string> _allowedIps = [];
    public IReadOnlyCollection<string> AllowedIps => _allowedIps.AsReadOnly();

    private readonly List<string> _permissions = [];
    public IReadOnlyCollection<string> Permissions => _permissions.AsReadOnly();

    private AdminAccount()
    {
        UserName = null!;
        Email = null!;
        FirstName = null!;
        LastName = null!;
        PasswordHash = null!;
    }

    private AdminAccount(
        string userName,
        string email,
        string firstName,
        string lastName,
        string passwordHash,
        AdminRole role,
        List<string> allowedIps,
        List<string> permissions,
        DateTime createdAtUtc)
    {
        UserName = userName;
        Email = email;
        FirstName = firstName;
        LastName = lastName;
        PasswordHash = passwordHash;
        Role = role;
        IsActive = true;
        CreatedAtUtc = createdAtUtc;
        _allowedIps = allowedIps;
        _permissions = permissions;
    }

    public bool IsLockedOutAt(DateTime utcNow) => LockedUntilUtc.HasValue && LockedUntilUtc.Value > utcNow;

    public bool IsIpAllowed(string? ipAddress)
    {
        if (_allowedIps.Count == 0)
            return true;

        if (string.IsNullOrWhiteSpace(ipAddress) || !IPAddress.TryParse(ipAddress.Trim(), out var parsed))
            return false;

        var normalized = parsed.ToString();
        return _allowedIps.Contains(normalized, StringComparer.OrdinalIgnoreCase);
    }

    public static Result<AdminAccount> Create(
        string userName,
        string email,
        string firstName,
        string lastName,
        string passwordHash,
        AdminRole role,
        DateTime utcNow,
        IEnumerable<string>? allowedIps = null,
        IEnumerable<string>? permissions = null)
    {
        var usernameResult = Username.Create(userName);
        if (usernameResult.IsFailure)
            return AdminErrors.InvalidUsername;

        var emailResult = ValueObjects.User.Email.Create(email);
        if (emailResult.IsFailure)
            return AdminErrors.InvalidEmail;

        if (string.IsNullOrWhiteSpace(firstName) || firstName.Trim().Length > 100)
            return AdminErrors.InvalidFirstName;

        if (string.IsNullOrWhiteSpace(lastName) || lastName.Trim().Length > 100)
            return AdminErrors.InvalidLastName;

        if (string.IsNullOrWhiteSpace(passwordHash) || passwordHash.Trim().Length > 512)
            return AdminErrors.InvalidPasswordHash;

        if (!Enum.IsDefined(role))
            return AdminErrors.InvalidRole;

        var ipsResult = NormalizeIps(allowedIps);
        if (ipsResult.IsFailure)
            return ipsResult.Error;

        var permsResult = NormalizePermissions(permissions);
        if (permsResult.IsFailure)
            return permsResult.Error;

        var admin = new AdminAccount(
            usernameResult.Value.Value,
            emailResult.Value.Value,
            firstName.Trim(),
            lastName.Trim(),
            passwordHash.Trim(),
            role,
            ipsResult.Value,
            permsResult.Value,
            utcNow);

        admin.AddDomainEvent(new AdminAccountCreatedDomainEvent(
            admin.Id,
            admin.UserName,
            admin.Role,
            utcNow));

        return admin;
    }

    public Result UpdateAccess(
        AdminRole role,
        IEnumerable<string>? allowedIps,
        IEnumerable<string>? permissions,
        bool isActive)
    {
        if (!Enum.IsDefined(role))
            return AdminErrors.InvalidRole;

        var ipsResult = NormalizeIps(allowedIps);
        if (ipsResult.IsFailure)
            return ipsResult.Error;

        var permsResult = NormalizePermissions(permissions);
        if (permsResult.IsFailure)
            return permsResult.Error;

        Role = role;
        IsActive = isActive;

        _allowedIps.Clear();
        _allowedIps.AddRange(ipsResult.Value);

        _permissions.Clear();
        _permissions.AddRange(permsResult.Value);

        return Result.Success();
    }

    public Result ConfigureTotpSecret(string totpSecret)
    {
        if (!IsActive)
            return AdminErrors.AccountInactive;

        if (IsTwoFactorActivated)
            return AdminErrors.TwoFactorAlreadyActivated;

        if (string.IsNullOrWhiteSpace(totpSecret) || totpSecret.Trim().Length > 256)
            return AdminErrors.InvalidTotpSecret;

        TotpSecret = totpSecret.Trim();
        return Result.Success();
    }

    public Result ActivateTwoFactor()
    {
        if (!IsActive)
            return AdminErrors.AccountInactive;

        if (IsTwoFactorActivated)
            return AdminErrors.TwoFactorAlreadyActivated;

        if (string.IsNullOrWhiteSpace(TotpSecret))
            return AdminErrors.TwoFactorNotConfigured;

        IsTwoFactorActivated = true;
        return Result.Success();
    }

    public void RecordFailedLogin(DateTime utcNow, int maxAttempts = 5, int lockoutMinutes = 15)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxAttempts);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lockoutMinutes);

        if (LockedUntilUtc.HasValue && LockedUntilUtc.Value <= utcNow)
        {
            FailedLoginAttempts = 0;
            LockedUntilUtc = null;
        }

        FailedLoginAttempts++;
        if (FailedLoginAttempts >= maxAttempts)
        {
            LockedUntilUtc = utcNow.AddMinutes(lockoutMinutes);
            AddDomainEvent(new AdminAccountLockedDomainEvent(Id, LockedUntilUtc.Value, utcNow));
        }
    }

    public void RecordSuccessfulLogin(DateTime utcNow)
    {
        FailedLoginAttempts = 0;
        LockedUntilUtc = null;
        LastLoginAtUtc = utcNow;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static Result<List<string>> NormalizeIps(IEnumerable<string>? ips)
    {
        var result = new List<string>();
        if (ips is null)
            return result;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in ips)
        {
            if (string.IsNullOrWhiteSpace(raw) || raw.Trim().Length > 64)
                return AdminErrors.InvalidIpAddress;

            if (!IPAddress.TryParse(raw.Trim(), out var parsed))
                return AdminErrors.InvalidIpAddress;

            var normalized = parsed.ToString();
            if (seen.Add(normalized))
                result.Add(normalized);
        }

        return result;
    }

    private static Result<List<string>> NormalizePermissions(IEnumerable<string>? permissions)
    {
        var result = new List<string>();
        if (permissions is null)
            return result;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in permissions)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return AdminErrors.InvalidPermission;

            var normalized = raw.Trim().ToLowerInvariant();
            if (normalized.Length > 100)
                return AdminErrors.InvalidPermission;

            if (seen.Add(normalized))
                result.Add(normalized);
        }

        return result;
    }
}